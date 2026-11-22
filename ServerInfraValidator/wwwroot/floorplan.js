const floorState = {
    mode: "spof", // "spof" | "heat"
    showAisles: true,
    selectedRackId: null,
    spofByRack: new Map(),
    drag: null,
    lastClickRackId: null,
    lastClickTime: 0
};

const FP_MARGIN = 34;

function getEffFootprint(widthM, depthM, rotationDeg) {
    const norm = ((rotationDeg % 360) + 360) % 360;
    return (norm === 90 || norm === 270)
        ? { w: depthM, d: widthM }
        : { w: widthM, d: depthM };
}

function getActiveDatacenter() {
    const dc = state.datacenters[0];
    if (!dc) return null;
    return {
        id: dc.id ?? dc.ID,
        name: dc.name,
        roomWidthM: dc.roomWidthM > 0 ? dc.roomWidthM : 6.0,
        roomLengthM: dc.roomLengthM > 0 ? dc.roomLengthM : 5.0
    };
}

function getSafeRackGeom(r) {
    const w = r.widthM > 0 ? r.widthM : 0.6;
    const d = r.depthM > 0 ? r.depthM : 1.0;
    const rot = ((r.rotationDeg || 0) % 360 + 360) % 360;
    const eff = getEffFootprint(w, d, rot);
    return {
        widthM: w,
        depthM: d,
        posXM: r.posXM >= 0 ? r.posXM : 0.5,
        posYM: r.posYM >= 0 ? r.posYM : 1.0,
        rotationDeg: rot,
        effW: eff.w,
        effD: eff.d
    };
}

window.findFreeRackSpot = function (widthM = 0.6, depthM = 1.0) {
    const dc = getActiveDatacenter();
    const roomW = dc ? dc.roomWidthM : 6.0;
    const roomL = dc ? dc.roomLengthM : 5.0;
    const eps = 0.001;

    const existing = (state.racks || []).map(getSafeRackGeom);

    for (let y = 1.0; y + depthM <= roomL + eps; y = Math.round((y + 0.2) * 10) / 10) {
        for (let x = 0.6; x + widthM <= roomW + eps; x = Math.round((x + 0.2) * 10) / 10) {
            const collides = existing.some(o =>
                x < o.posXM + o.effW - eps &&
                x + widthM > o.posXM + eps &&
                y < o.posYM + o.effD - eps &&
                y + depthM > o.posYM + eps
            );
            if (!collides) return { x, y };
        }
    }
    return { x: 0, y: 0 };
};

function getHeatColor(rack) {
    const ratio = rack.maxCoolingCapacityBtu > 0
        ? rack.heatOutputBtu / rack.maxCoolingCapacityBtu
        : 0;
    if (rack.heatOutputBtu <= 0) return { fill: "#1e293b", stroke: "#64748b" };
    if (ratio < 0.25) return { fill: "#0c4a6e", stroke: "#38bdf8" };
    if (ratio < 0.55) return { fill: "#14532d", stroke: "#4ade80" };
    if (ratio < 0.80) return { fill: "#78350f", stroke: "#fbbf24" };
    return { fill: "#7f1d1d", stroke: "#f87171" };
}

function getSpofColor(rack) {
    const spof = floorState.spofByRack.get(rack.rackId);
    if (!spof || (spof.totalServersChecked === 0 && spof.powerLoadWarnings.length === 0)) {
        return { fill: "#1e293b", stroke: "#94a3b8" };
    }
    return spof.isHealthy
        ? { fill: "#14532d", stroke: "#22c55e" }
        : { fill: "#7f1d1d", stroke: "#ef4444" };
}

function getServiceZones(geom) {
    const { posXM: x, posYM: y, effW: w, effD: d, rotationDeg: rot } = geom;
    const coldDepth = 1.0;
    const hotDepth = 0.8;

    if (rot === 0) {
        return {
            cold: { x, y: y + d, w, h: coldDepth },
            hot: { x, y: y - hotDepth, w, h: hotDepth },
            frontBar: { x1: x, y1: y + d, x2: x + w, y2: y + d }
        };
    }
    if (rot === 90) {
        return {
            cold: { x: x - coldDepth, y, w: coldDepth, h: d },
            hot: { x: x + w, y, w: hotDepth, h: d },
            frontBar: { x1: x, y1: y, x2: x, y2: y + d }
        };
    }
    if (rot === 180) {
        return {
            cold: { x, y: y - coldDepth, w, h: coldDepth },
            hot: { x, y: y + d, w, h: hotDepth },
            frontBar: { x1: x, y1: y, x2: x + w, y2: y }
        };
    }
    return {
        cold: { x: x + w, y, w: coldDepth, h: d },
        hot: { x: x - hotDepth, y, w: hotDepth, h: d },
        frontBar: { x1: x + w, y1: y, x2: x + w, y2: y + d }
    };
}

function rectsOverlap(a, b, eps = 0.001) {
    return a.x < b.x + b.w - eps &&
           a.x + a.w > b.x + eps &&
           a.y < b.y + b.h - eps &&
           a.y + a.h > b.y + eps;
}

function checkClearanceAdvisories(racks, roomW, roomL) {
    const warnings = [];
    const eps = 0.001;

    const items = racks.map(r => {
        const g = getSafeRackGeom(r);
        return {
            rack: r,
            body: { x: g.posXM, y: g.posYM, w: g.effW, h: g.effD },
            zones: getServiceZones(g)
        };
    });

    for (const item of items) {
        const { cold: c, hot: h } = item.zones;

        const frontBlockedWall = c.x < -eps || c.y < -eps || c.x + c.w > roomW + eps || c.y + c.h > roomL + eps;
        const rearBlockedWall = h.x < -eps || h.y < -eps || h.x + h.w > roomW + eps || h.y + h.h > roomL + eps;

        const frontBlockedRack = items.some(other =>
            other.rack.rackId !== item.rack.rackId && rectsOverlap(c, other.body, eps)
        );
        const rearBlockedRack = items.some(other =>
            other.rack.rackId !== item.rack.rackId && rectsOverlap(h, other.body, eps)
        );

        if (frontBlockedWall || frontBlockedRack) {
            warnings.push(`Szafa '${item.rack.name}': mniej niż 1.0 m przestrzeni serwisowej przed frontem (zimny korytarz).`);
        }
        if (rearBlockedWall || rearBlockedRack) {
            warnings.push(`Szafa '${item.rack.name}': mniej niż 0.8 m przestrzeni dostępowej z tyłu (ciepły korytarz).`);
        }

        // Konflikt termiczny: gorące powietrze z tyłu innej szafy trafia do zimnego korytarza tej szafy
        for (const other of items) {
            if (other.rack.rackId === item.rack.rackId) continue;
            if (rectsOverlap(c, other.zones.hot, eps)) {
                warnings.push(`Konflikt termiczny: ciepły korytarz szafy '${other.rack.name}' nachodzi na zimny korytarz szafy '${item.rack.name}'.`);
            }
        }
    }

    return warnings;
}

function populateLayoutBar() {
    const bar = document.getElementById("rackLayoutBar");
    const rack = (state.racks || []).find(r => r.rackId === floorState.selectedRackId);
    if (!rack) {
        bar.classList.add("hidden");
        return;
    }

    const g = getSafeRackGeom(rack);
    bar.classList.remove("hidden");
    document.getElementById("fpSelectedName").textContent = `${rack.name} (obrót: ${g.rotationDeg}°)`;
    document.getElementById("fpPosX").value = g.posXM.toFixed(1);
    document.getElementById("fpPosY").value = g.posYM.toFixed(1);
    document.getElementById("fpWidth").value = g.widthM.toFixed(1);
    document.getElementById("fpDepth").value = g.depthM.toFixed(1);
}

async function openRackInWorkspace(rackId) {
    state.currentRackId = rackId;
    floorState.selectedRackId = rackId;
    document.getElementById("rackSelect").value = rackId;
    resetDeviceForm();
    await loadCurrentRackDetails();
    switchTab("tab-spof");
    showToast(`Otwarto szafę: ${state.currentRack?.name || ""}`);
}

async function saveRackLayout(rackId, payload) {
    const errEl = document.getElementById("floorplanError");
    errEl.classList.add("hidden");

    try {
        await apiFetch(`/api/Racks/${rackId}/layout`, {
            method: "PUT",
            body: JSON.stringify(payload)
        });
        showToast("Zapisano położenie szafy.");
        await loadAll(state.currentRackId);
    } catch (err) {
        errEl.textContent = err.message;
        errEl.classList.remove("hidden");
        showToast(err.message, true);
        drawFloorPlanSvg();
    }
}

function formatRackLabelLines(name, maxChars, maxLines) {
    let clean = name.trim();
    if (clean.length > maxChars && clean.includes("(")) {
        const beforeParen = clean.split("(")[0].trim();
        if (beforeParen.length > 0) clean = beforeParen;
    }

    const words = clean.split(/\s+/);
    const lines = [];
    let current = "";

    for (const word of words) {
        const candidate = current ? `${current} ${word}` : word;
        if (candidate.length <= maxChars) {
            current = candidate;
        } else {
            if (current) lines.push(current);
            if (lines.length === maxLines) {
                current = "";
                break;
            }
            current = word.length > maxChars
                ? word.slice(0, Math.max(1, maxChars - 1)) + "…"
                : word;
        }
    }
    if (current && lines.length < maxLines) lines.push(current);

    const joinedWords = words.join(" ");
    if (lines.length === maxLines && lines.join(" ").length < joinedWords.length && !lines[maxLines - 1].endsWith("…")) {
        const last = lines[maxLines - 1];
        lines[maxLines - 1] = last.slice(0, Math.max(1, maxChars - 1)) + "…";
    }

    return lines;
}

function drawFloorPlanSvg() {
    const canvas = document.getElementById("floorplanCanvas");
    const advisoryEl = document.getElementById("floorplanAdvisory");
    if (!canvas) return;

    const dc = getActiveDatacenter();
    if (!dc) {
        canvas.innerHTML = `<div class="empty-state">Brak serwerowni. Kliknij <strong>Załaduj dane Demo</strong> lub utwórz nową szafę.</div>`;
        advisoryEl.classList.add("hidden");
        document.getElementById("rackLayoutBar").classList.add("hidden");
        return;
    }

    const roomW = dc.roomWidthM;
    const roomL = dc.roomLengthM;
    const racks = state.racks || [];

    const totalPower = racks.reduce((s, r) => s + r.usedPowerW, 0);
    const totalBtu = Math.round(racks.reduce((s, r) => s + r.heatOutputBtu, 0));
    document.getElementById("roomWidthInput").value = roomW;
    document.getElementById("roomLengthInput").value = roomL;
    document.getElementById("roomSummary").textContent =
        `${(roomW * roomL).toFixed(1)} m² • Szaf: ${racks.length} • Łącznie: ${totalPower} W (${totalBtu} BTU/h)`;

    if (!floorState.selectedRackId || !racks.some(r => r.rackId === floorState.selectedRackId)) {
        floorState.selectedRackId = state.currentRackId || racks[0]?.rackId || null;
    }

    const scale = Math.min(82, Math.max(26, Math.floor(620 / Math.max(roomW, roomL))));
    const innerW = roomW * scale;
    const innerH = roomL * scale;
    const svgW = innerW + FP_MARGIN * 2;
    const svgH = innerH + FP_MARGIN * 2;

    // Siatka metryczna
    let gridSvg = "";
    for (let x = 0; x <= roomW + 0.001; x = Math.round((x + 0.5) * 10) / 10) {
        const px = FP_MARGIN + x * scale;
        const isMeter = Math.abs(x - Math.round(x)) < 0.01;
        gridSvg += `<line x1="${px}" y1="${FP_MARGIN}" x2="${px}" y2="${FP_MARGIN + innerH}"
                          stroke="${isMeter ? "#1e293b" : "#111827"}" stroke-width="${isMeter ? 1.2 : 0.8}"
                          ${isMeter ? "" : 'stroke-dasharray="3,3"'} />`;
        if (isMeter) {
            gridSvg += `<text x="${px}" y="${FP_MARGIN - 8}" text-anchor="middle" fill="#64748b" font-size="10" font-family="monospace">${x.toFixed(0)}m</text>`;
        }
    }
    for (let y = 0; y <= roomL + 0.001; y = Math.round((y + 0.5) * 10) / 10) {
        const py = FP_MARGIN + y * scale;
        const isMeter = Math.abs(y - Math.round(y)) < 0.01;
        gridSvg += `<line x1="${FP_MARGIN}" y1="${py}" x2="${FP_MARGIN + innerW}" y2="${py}"
                          stroke="${isMeter ? "#1e293b" : "#111827"}" stroke-width="${isMeter ? 1.2 : 0.8}"
                          ${isMeter ? "" : 'stroke-dasharray="3,3"'} />`;
        if (isMeter) {
            gridSvg += `<text x="${FP_MARGIN - 8}" y="${py + 3}" text-anchor="end" fill="#64748b" font-size="10" font-family="monospace">${y.toFixed(0)}m</text>`;
        }
    }

    // Strefy serwisowe
    let aislesSvg = "";
    if (floorState.showAisles) {
        for (const r of racks) {
            const g = getSafeRackGeom(r);
            const z = getServiceZones(g);
            aislesSvg += `
                <rect x="${FP_MARGIN + z.cold.x * scale}" y="${FP_MARGIN + z.cold.y * scale}"
                      width="${z.cold.w * scale}" height="${z.cold.h * scale}"
                      fill="rgba(56, 189, 248, 0.13)" stroke="rgba(56, 189, 248, 0.35)" stroke-dasharray="4,3" />
                <rect x="${FP_MARGIN + z.hot.x * scale}" y="${FP_MARGIN + z.hot.y * scale}"
                      width="${z.hot.w * scale}" height="${z.hot.h * scale}"
                      fill="rgba(239, 68, 68, 0.12)" stroke="rgba(239, 68, 68, 0.32)" stroke-dasharray="4,3" />
            `;
        }
    }

    // Szafy Rack + indywidualne maski przycinania tekstu (clipPath)
    let rackClipsSvg = "";
    let racksSvg = "";
    for (const r of racks) {
        const g = getSafeRackGeom(r);
        const rx = FP_MARGIN + g.posXM * scale;
        const ry = FP_MARGIN + g.posYM * scale;
        const rw = g.effW * scale;
        const rh = g.effD * scale;

        const colors = floorState.mode === "heat" ? getHeatColor(r) : getSpofColor(r);
        const isSelected = r.rackId === floorState.selectedRackId;
        const z = getServiceZones(g);

        const fx1 = (z.frontBar.x1 - g.posXM) * scale;
        const fy1 = (z.frontBar.y1 - g.posYM) * scale;
        const fx2 = (z.frontBar.x2 - g.posXM) * scale;
        const fy2 = (z.frontBar.y2 - g.posYM) * scale;

        // Zawsze poziome etykiety dopasowane do szerokości szafy (zawijanie max 2 linie)
        const textMaxW = rw - 8;
        const fontSize = textMaxW < 42 ? 8.5 : 9.5;
        const maxChars = Math.max(3, Math.floor(textMaxW / (fontSize * 0.58)));
        const maxLines = rh >= 48 ? 2 : 1;

        const nameLines = formatRackLabelLines(r.name, maxChars, maxLines);

        const metricLine = floorState.mode === "heat"
            ? (r.heatOutputBtu >= 1000
                ? `${(r.heatOutputBtu / 1000).toFixed(1)}k BTU`
                : `${Math.round(r.heatOutputBtu)} BTU`)
            : `${r.usedPowerW}W`;

        const showMetric = rh >= 36;
        const lineH = fontSize + 2;
        const metricH = 11;
        const totalTextH = nameLines.length * lineH + (showMetric ? metricH : 0);
        let currY = (rh - totalTextH) / 2 + fontSize * 0.85;

        const nameSvg = nameLines.map(line => {
            const y = currY;
            currY += lineH;
            return `<text x="${rw / 2}" y="${y}" text-anchor="middle" fill="#f8fafc"
                          font-size="${fontSize}" font-weight="700" font-family="Segoe UI, sans-serif">${escapeHtml(line)}</text>`;
        }).join("");

        rackClipsSvg += `
            <clipPath id="rackClip-${r.rackId}">
                <rect x="2" y="2" width="${Math.max(1, rw - 4)}" height="${Math.max(1, rh - 4)}" rx="2" />
            </clipPath>
        `;

        racksSvg += `
            <g class="fp-rack" data-rack-id="${r.rackId}" transform="translate(${rx}, ${ry})">
                <rect width="${rw}" height="${rh}" rx="4"
                      fill="${colors.fill}"
                      stroke="${isSelected ? "#ffffff" : colors.stroke}"
                      stroke-width="${isSelected ? 2.6 : 1.8}" />
                <line x1="${fx1}" y1="${fy1}" x2="${fx2}" y2="${fy2}"
                      stroke="#38bdf8" stroke-width="4" stroke-linecap="round" />
                <g clip-path="url(#rackClip-${r.rackId})">
                    ${nameSvg}
                    ${showMetric ? `
                        <text x="${rw / 2}" y="${currY + 1}" text-anchor="middle" fill="#cbd5e1"
                              font-size="${Math.max(8, fontSize - 1)}" font-family="monospace">${escapeHtml(metricLine)}</text>
                    ` : ""}
                </g>
                <title>${escapeHtml(r.name)} (${g.widthM}m × ${g.depthM}m, X=${g.posXM}m, Y=${g.posYM}m, obrót ${g.rotationDeg}°). Przeciągnij, aby przesunąć; kliknij 2×, aby otworzyć szafę.</title>
            </g>
        `;
    }

    canvas.innerHTML = `
        <svg id="floorplanSvg" width="${svgW}" height="${svgH}" viewBox="0 0 ${svgW} ${svgH}" xmlns="http://www.w3.org/2000/svg">
            <defs>
                <clipPath id="roomClip">
                    <rect x="${FP_MARGIN}" y="${FP_MARGIN}" width="${innerW}" height="${innerH}" />
                </clipPath>
                ${rackClipsSvg}
            </defs>
            <rect x="${FP_MARGIN}" y="${FP_MARGIN}" width="${innerW}" height="${innerH}"
                  fill="#0b1220" stroke="#475569" stroke-width="2.5" />
            ${gridSvg}
            <g clip-path="url(#roomClip)">${aislesSvg}</g>
            ${racksSvg}
        </svg>
    `;

    // Podpięcie drag & drop
    const svgEl = document.getElementById("floorplanSvg");
    svgEl.querySelectorAll(".fp-rack").forEach(el => {
        el.addEventListener("mousedown", (e) => {
            if (e.button !== 0) return;
            e.preventDefault();
            const rackId = Number(el.dataset.rackId);
            const rack = racks.find(r => r.rackId === rackId);
            if (!rack) return;

            const g = getSafeRackGeom(rack);
            floorState.drag = {
                rackId,
                el,
                geom: g,
                startClientX: e.clientX,
                startClientY: e.clientY,
                currentX: g.posXM,
                currentY: g.posYM,
                moved: false,
                scale,
                roomW,
                roomL,
                svgW,
                svgH,
                svgRect: svgEl.getBoundingClientRect()
            };
            el.classList.add("dragging");
        });
    });

    const advisories = checkClearanceAdvisories(racks, roomW, roomL);
    if (advisories.length > 0) {
        advisoryEl.classList.remove("hidden");
        advisoryEl.innerHTML = `<strong>Zalecenia ergonomii (korytarze serwisowe):</strong><br>` +
            advisories.map(escapeHtml).join("<br>");
    } else {
        advisoryEl.classList.add("hidden");
    }

    populateLayoutBar();
}

window.renderFloorPlan = async function () {
    const racks = state.racks || [];
    if (racks.length > 0) {
        try {
            const reports = await Promise.all(
                racks.map(r => apiFetch(`/api/Spof/analyze-rack/${r.rackId}`).catch(() => null))
            );
            floorState.spofByRack.clear();
            reports.forEach(rep => {
                if (rep) floorState.spofByRack.set(rep.rackId, rep);
            });
        } catch {
            // Jeśli pojedynczy raport zawiedzie, rysujemy z dostępnych danych
        }
    }
    drawFloorPlanSvg();
};

document.addEventListener("DOMContentLoaded", () => {
    const btnSpof = document.getElementById("btnFpSpof");
    const btnHeat = document.getElementById("btnFpHeat");
    const chkAisles = document.getElementById("chkFpAisles");

    const syncButtons = () => {
        btnSpof.className = `btn btn-sm ${floorState.mode === "spof" ? "btn-primary" : "btn-secondary"}`;
        btnHeat.className = `btn btn-sm ${floorState.mode === "heat" ? "btn-primary" : "btn-secondary"}`;
    };

    btnSpof?.addEventListener("click", () => {
        floorState.mode = "spof";
        syncButtons();
        drawFloorPlanSvg();
    });

    btnHeat?.addEventListener("click", () => {
        floorState.mode = "heat";
        syncButtons();
        drawFloorPlanSvg();
    });

    chkAisles?.addEventListener("change", (e) => {
        floorState.showAisles = e.target.checked;
        drawFloorPlanSvg();
    });

    document.getElementById("roomDimsForm")?.addEventListener("submit", async (e) => {
        e.preventDefault();
        const dc = getActiveDatacenter();
        if (!dc) return showToast("Najpierw utwórz serwerownię lub załaduj dane Demo.", true);

        const errEl = document.getElementById("floorplanError");
        errEl.classList.add("hidden");

        try {
            await apiFetch(`/api/Datacenters/${dc.id}/room`, {
                method: "PUT",
                body: JSON.stringify({
                    roomWidthM: Number(document.getElementById("roomWidthInput").value),
                    roomLengthM: Number(document.getElementById("roomLengthInput").value)
                })
            });
            showToast("Zaktualizowano wymiary pomieszczenia.");
            await loadAll(state.currentRackId);
        } catch (err) {
            errEl.textContent = err.message;
            errEl.classList.remove("hidden");
        }
    });

    document.getElementById("btnFpSave")?.addEventListener("click", async () => {
        const rack = (state.racks || []).find(r => r.rackId === floorState.selectedRackId);
        if (!rack) return;
        const g = getSafeRackGeom(rack);

        await saveRackLayout(rack.rackId, {
            posXM: Number(document.getElementById("fpPosX").value),
            posYM: Number(document.getElementById("fpPosY").value),
            widthM: Number(document.getElementById("fpWidth").value),
            depthM: Number(document.getElementById("fpDepth").value),
            rotationDeg: g.rotationDeg
        });
    });

    document.getElementById("btnFpRotate")?.addEventListener("click", async () => {
        const rack = (state.racks || []).find(r => r.rackId === floorState.selectedRackId);
        if (!rack) return;
        const g = getSafeRackGeom(rack);

        await saveRackLayout(rack.rackId, {
            posXM: g.posXM,
            posYM: g.posYM,
            widthM: g.widthM,
            depthM: g.depthM,
            rotationDeg: (g.rotationDeg + 90) % 360
        });
    });

    document.getElementById("btnFpOpenRack")?.addEventListener("click", async () => {
        if (!floorState.selectedRackId) return;
        await openRackInWorkspace(floorState.selectedRackId);
    });

    window.addEventListener("mousemove", (e) => {
        const d = floorState.drag;
        if (!d) return;

        const dxPx = e.clientX - d.startClientX;
        const dyPx = e.clientY - d.startClientY;
        if (Math.hypot(dxPx, dyPx) > 4) d.moved = true;
        if (!d.moved) return;

        const dxSvg = dxPx * (d.svgW / d.svgRect.width);
        const dySvg = dyPx * (d.svgH / d.svgRect.height);

        let nx = Math.round((d.geom.posXM + dxSvg / d.scale) * 10) / 10;
        let ny = Math.round((d.geom.posYM + dySvg / d.scale) * 10) / 10;

        nx = Math.max(0, Math.min(Math.round((d.roomW - d.geom.effW) * 10) / 10, nx));
        ny = Math.max(0, Math.min(Math.round((d.roomL - d.geom.effD) * 10) / 10, ny));

        d.currentX = nx;
        d.currentY = ny;

        const tx = FP_MARGIN + nx * d.scale;
        const ty = FP_MARGIN + ny * d.scale;
        d.el.setAttribute("transform", `translate(${tx}, ${ty})`);

        if (floorState.selectedRackId === d.rackId) {
            document.getElementById("fpPosX").value = nx.toFixed(1);
            document.getElementById("fpPosY").value = ny.toFixed(1);
        }
    });

    window.addEventListener("mouseup", async () => {
        const d = floorState.drag;
        if (!d) return;
        d.el.classList.remove("dragging");
        floorState.drag = null;

        floorState.selectedRackId = d.rackId;

        if (!d.moved) {
            const now = Date.now();
            const isDoubleClick = (floorState.lastClickRackId === d.rackId) && (now - floorState.lastClickTime < 350);
            floorState.lastClickRackId = d.rackId;
            floorState.lastClickTime = now;

            if (isDoubleClick) {
                floorState.lastClickTime = 0;
                await openRackInWorkspace(d.rackId);
                return;
            }

            drawFloorPlanSvg();
            return;
        }

        if (Math.abs(d.currentX - d.geom.posXM) < 0.01 && Math.abs(d.currentY - d.geom.posYM) < 0.01) {
            drawFloorPlanSvg();
            return;
        }

        await saveRackLayout(d.rackId, {
            posXM: d.currentX,
            posYM: d.currentY,
            widthM: d.geom.widthM,
            depthM: d.geom.depthM,
            rotationDeg: d.geom.rotationDeg
        });
    });
});