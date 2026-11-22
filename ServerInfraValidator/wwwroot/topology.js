const topoState = {
    mode: "power", // "power" | "network"
    failedNodeId: null,
    lastRackId: null
};

const NODE_W = 180;
const NODE_H = 66;
const GAP_X = 24;
const GAP_Y = 86;
const PAD_X = 24;
const PAD_Y = 26;

const TYPE_ACCENTS = {
    0: "#3b82f6", // Server
    1: "#14b8a6", // Switch
    2: "#f59e0b", // PDU
    3: "#8b5cf6", // UPS
    4: "#6366f1"  // Router
};

function getAllKnownDevicesMap() {
    const map = new Map();
    for (const r of (state.racks || [])) {
        for (const d of (r.devices || [])) map.set(d.id, d);
    }
    for (const d of (state.currentRack?.devices || [])) map.set(d.id, d);
    return map;
}

function getUpstreamSet(startId, graphMap, excludedId) {
    const visited = new Set();
    const queue = [startId];
    while (queue.length > 0) {
        const curr = queue.shift();
        for (const next of (graphMap.get(curr) || [])) {
            if (next === excludedId || next === startId) continue;
            if (!visited.has(next)) {
                visited.add(next);
                queue.push(next);
            }
        }
    }
    return visited;
}

function evaluateSimulation(nodes, edges, mode, failedId) {
    // graphMap: dziecko (consumer/source) -> lista rodziców (provider/target)
    const graphMap = new Map();
    for (const n of nodes) graphMap.set(n.id, []);
    for (const e of edges) {
        if (!graphMap.has(e.childId)) graphMap.set(e.childId, []);
        graphMap.get(e.childId).push(e.parentId);
    }

    const isInfraSource = (d) => mode === "power"
        ? (d.type === 2 || d.type === 3)
        : (d.type === 1 || d.type === 4);

    // Korzenie to urządzenia infrastrukturalne bez dalszego zasilania/uplinku w górę
    const roots = new Set(
        nodes
            .filter(d => isInfraSource(d) && (graphMap.get(d.id)?.length || 0) === 0)
            .map(d => d.id)
    );

    const aliveIds = new Set();
    for (const n of nodes) {
        if (n.id === failedId) continue;
        if (roots.has(n.id)) {
            aliveIds.add(n.id);
            continue;
        }
        const upstream = getUpstreamSet(n.id, graphMap, failedId);
        for (const upId of upstream) {
            if (roots.has(upId)) {
                aliveIds.add(n.id);
                break;
            }
        }
    }

    // Przeliczanie na żywo rozpływu mocy w watach (dla trybu zasilania)
    const liveLoads = new Map();
    if (mode === "power") {
        const distribute = (currId, watts, pathVisited) => {
            const activeParents = [...new Set(graphMap.get(currId) || [])]
                .filter(pid => aliveIds.has(pid) && !pathVisited.has(pid));
            if (activeParents.length === 0) return;

            const share = watts / activeParents.length;
            for (const pid of activeParents) {
                liveLoads.set(pid, (liveLoads.get(pid) || 0) + share);
                pathVisited.add(pid);
                distribute(pid, share, pathVisited);
                pathVisited.delete(pid);
            }
        };

        for (const n of nodes) {
            if (n.powerDrawW > 0 && n.id !== failedId && aliveIds.has(n.id)) {
                distribute(n.id, n.powerDrawW, new Set([n.id]));
            }
        }
    }

    return { aliveIds, liveLoads, roots };
}

window.renderTopology = function () {
    const canvas = document.getElementById("topologyCanvas");
    const banner = document.getElementById("topoSimBanner");
    const btnReset = document.getElementById("btnTopoReset");
    if (!canvas) return;

    if (!state.currentRack) {
        canvas.innerHTML = `<div class="empty-state">Wybierz szafę, aby wyświetlić graf topologii.</div>`;
        return;
    }

    if (state.currentRackId !== topoState.lastRackId) {
        topoState.failedNodeId = null;
        topoState.lastRackId = state.currentRackId;
    }

    const rackDevices = state.currentRack.devices || [];
    const allDevicesMap = getAllKnownDevicesMap();
    const rackIds = new Set(rackDevices.map(d => d.id));
    const mode = topoState.mode;

    // Dobór połączeń i węzłów dla bieżącej warstwy
    let edges = [];
    const nodeMap = new Map();

    if (mode === "power") {
        for (const d of rackDevices) nodeMap.set(d.id, d);
        for (const c of state.powerConnections) {
            if (rackIds.has(c.consumerDeviceId) || rackIds.has(c.providerDeviceId)) {
                const consumer = allDevicesMap.get(c.consumerDeviceId) || c.consumerDevice;
                const provider = allDevicesMap.get(c.providerDeviceId) || c.providerDevice;
                if (consumer && provider) {
                    nodeMap.set(consumer.id, consumer);
                    nodeMap.set(provider.id, provider);
                    edges.push({ parentId: provider.id, childId: consumer.id, label: c.psuIdentifier });
                }
            }
        }
    } else {
        for (const d of rackDevices) {
            if (d.type === 0 || d.type === 1 || d.type === 4) nodeMap.set(d.id, d);
        }
        for (const c of state.networkConnections) {
            if (rackIds.has(c.sourceDeviceId) || rackIds.has(c.targetDeviceId)) {
                const source = allDevicesMap.get(c.sourceDeviceId) || c.sourceDevice;
                const target = allDevicesMap.get(c.targetDeviceId) || c.targetDevice;
                if (source && target) {
                    nodeMap.set(source.id, source);
                    nodeMap.set(target.id, target);
                    edges.push({ parentId: target.id, childId: source.id, label: c.portInfo });
                }
            }
        }
    }

    const nodes = [...nodeMap.values()];
    if (nodes.length === 0) {
        canvas.innerHTML = `<div class="empty-state">Brak urządzeń w tej warstwie topologii.</div>`;
        return;
    }

    // Podział na poziomy (warstwy hierarchii z góry na dół)
    let tiers;
    if (mode === "power") {
        tiers = [
            nodes.filter(d => d.type === 3), // UPS
            nodes.filter(d => d.type === 2), // PDU
            nodes.filter(d => d.type === 0 || d.type === 1 || d.type === 4) // Odbiorniki
        ].filter(t => t.length > 0);
    } else {
        tiers = [
            nodes.filter(d => d.type === 4), // Router
            nodes.filter(d => d.type === 1), // Switch
            nodes.filter(d => d.type === 0)  // Serwer
        ].filter(t => t.length > 0);
    }

    tiers.forEach(tier => tier.sort((a, b) => a.name.localeCompare(b.name)));

    const maxCols = Math.max(...tiers.map(t => t.length));
    const svgW = Math.max(620, maxCols * NODE_W + (maxCols - 1) * GAP_X + PAD_X * 2);
    const svgH = tiers.length * NODE_H + (tiers.length - 1) * GAP_Y + PAD_Y * 2;

    const pos = new Map();
    tiers.forEach((tier, rowIdx) => {
        const rowW = tier.length * NODE_W + (tier.length - 1) * GAP_X;
        const startX = (svgW - rowW) / 2;
        const y = PAD_Y + rowIdx * (NODE_H + GAP_Y);
        tier.forEach((dev, colIdx) => {
            pos.set(dev.id, {
                x: startX + colIdx * (NODE_W + GAP_X),
                y,
                rowIdx
            });
        });
    });

    const spof = state.currentSpof || {};
    const spofNodeSet = new Set(mode === "power" ? (spof.spofPowerNodeIds || []) : (spof.spofNetworkNodeIds || []));
    const overloadedSet = new Set(spof.overloadedPowerNodeIds || []);
    const spofServerSet = new Set((spof.deviceReports || []).filter(r => !r.isRedundant).map(r => r.deviceId));

    const sim = evaluateSimulation(nodes, edges, mode, topoState.failedNodeId);

    // Banner symulacji
    if (topoState.failedNodeId !== null && nodeMap.has(topoState.failedNodeId)) {
        const failedDev = nodeMap.get(topoState.failedNodeId);
        const deadServers = nodes.filter(n => n.type === 0 && !sim.aliveIds.has(n.id));
        const overloadedNow = mode === "power"
            ? nodes.filter(n => n.maxOutputPowerW > 0 && (sim.liveLoads.get(n.id) || 0) > n.maxOutputPowerW)
            : [];

        banner.className = "topo-banner sim-active";
        banner.textContent =
            `⚡ SYMULACJA AWARII: Wyłączono '${failedDev.name}'. ` +
            `Odcięte serwery: ${deadServers.length}` +
            (mode === "power" ? ` • Przeciążone PDU/UPS: ${overloadedNow.length}` : "") +
            ` (kliknij węzeł ponownie, aby przywrócić).`;
        btnReset.classList.remove("hidden");
    } else {
        banner.className = "topo-banner";
        banner.textContent = "Kliknij dowolne urządzenie na grafie, aby zasymulować jego awarię (test N-1 na żywo).";
        btnReset.classList.add("hidden");
    }

    // Grupowanie równoległych kabli między tą samą parą urządzeń (np. eth0 i eth1 do tego samego switcha)
    const pairCounts = new Map();
    const pairIndex = new Map();
    for (const e of edges) {
        const key = `${e.parentId}->${e.childId}`;
        pairCounts.set(key, (pairCounts.get(key) || 0) + 1);
    }

    // Rysowanie krawędzi (kabli)
    let edgesSvg = "";
    for (const e of edges) {
        const p1 = pos.get(e.parentId);
        const p2 = pos.get(e.childId);
        if (!p1 || !p2) continue;

        const key = `${e.parentId}->${e.childId}`;
        const total = pairCounts.get(key);
        const idx = pairIndex.get(key) || 0;
        pairIndex.set(key, idx + 1);

        const spread = (idx - (total - 1) / 2) * 38;
        const sx = p1.x + NODE_W / 2 + spread * 0.35;
        const sy = p1.y + NODE_H;
        const ex = p2.x + NODE_W / 2 + spread * 0.35;
        const ey = p2.y;

        const midY = (sy + ey) / 2;
        const c1x = sx + spread * 0.5;
        const c1y = midY;
        const c2x = ex + spread * 0.5;
        const c2y = midY;

        const isDead = topoState.failedNodeId !== null &&
            (e.parentId === topoState.failedNodeId || e.childId === topoState.failedNodeId || !sim.aliveIds.has(e.parentId));
        const isSpofEdge = !isDead && spofNodeSet.has(e.parentId);

        const stroke = isDead ? "#475569" : (isSpofEdge ? "#ef4444" : (mode === "power" ? "#f59e0b" : "#38bdf8"));
        const dash = isDead ? `stroke-dasharray="5,5"` : "";
        const opacity = isDead ? "0.45" : "0.85";

        const mx = 0.125 * sx + 0.375 * c1x + 0.375 * c2x + 0.125 * ex;
        const my = 0.125 * sy + 0.375 * c1y + 0.375 * c2y + 0.125 * ey;
        const labelText = escapeHtml(e.label);
        const pillW = Math.max(38, e.label.length * 6.5 + 12);

        edgesSvg += `
            <path d="M ${sx} ${sy} C ${c1x} ${c1y}, ${c2x} ${c2y}, ${ex} ${ey}"
                  fill="none" stroke="${stroke}" stroke-width="${isDead ? 1.8 : 2.4}" ${dash} opacity="${opacity}" />
            <rect x="${mx - pillW / 2}" y="${my - 9}" width="${pillW}" height="18" rx="4"
                  fill="#0f172a" stroke="${stroke}" stroke-width="1" opacity="${isDead ? 0.5 : 0.95}" />
            <text x="${mx}" y="${my + 4}" text-anchor="middle" fill="#e2e8f0" font-size="10" font-family="monospace">${labelText}</text>
        `;
    }

    // Rysowanie węzłów (urządzeń)
    let nodesSvg = "";
    for (const dev of nodes) {
        const p = pos.get(dev.id);
        if (!p) continue;

        const isFailed = dev.id === topoState.failedNodeId;
        const isAlive = sim.aliveIds.has(dev.id);
        const isSpof = spofNodeSet.has(dev.id);
        const isSimActive = topoState.failedNodeId !== null;

        let liveLoad = Math.round(sim.liveLoads.get(dev.id) || 0);
        let failoverPeak = Math.round(spof.failoverPowerLoadsW?.[dev.id] || 0);
        let isOverloadedNow = mode === "power" && dev.maxOutputPowerW > 0 && liveLoad > dev.maxOutputPowerW;
        let isOverloadedN1 = mode === "power" && overloadedSet.has(dev.id);

        // Kolory ramki i etykiety statusu
        let borderColor = "#22c55e";
        let bgFill = "#111c33";
        let badgeText = "";
        let badgeColor = "";
        let strokeDash = "";

        if (isFailed) {
            borderColor = "#ef4444";
            bgFill = "#2a1215";
            badgeText = "✕ AWARIA";
            badgeColor = "#dc2626";
            strokeDash = `stroke-dasharray="6,3"`;
        } else if (isSimActive && !isAlive) {
            borderColor = "#ef4444";
            bgFill = "#261218";
            badgeText = mode === "power" ? "BRAK PRĄDU" : "BRAK SIECI";
            badgeColor = "#b91c1c";
        } else if (isOverloadedNow) {
            borderColor = "#f59e0b";
            bgFill = "#291d0e";
            badgeText = "PRZECIĄŻENIE!";
            badgeColor = "#d97706";
        } else if (!isSimActive && isSpof) {
            borderColor = "#ef4444";
            bgFill = "#23141b";
            badgeText = "SPOF";
            badgeColor = "#dc2626";
        } else if (!isSimActive && isOverloadedN1) {
            borderColor = "#f59e0b";
            bgFill = "#241b10";
            badgeText = "RYZYKO N-1";
            badgeColor = "#d97706";
        } else if (!isSimActive && dev.type === 0 && spofServerSet.has(dev.id)) {
            borderColor = "#f87171";
            badgeText = "BRAK 2N";
            badgeColor = "#991b1b";
        }

        // Dolna linia metryk na kafelku
        let subInfo = `${TYPE_NAMES[dev.type]} • U${dev.startU}`;
        if (mode === "power") {
            if (dev.type === 2 || dev.type === 3) {
                const cap = dev.maxOutputPowerW > 0 ? ` / ${dev.maxOutputPowerW}W` : "W";
                subInfo = isSimActive
                    ? `Obc.: ${liveLoad}${cap}`
                    : `Norm: ${liveLoad}W • N-1: ${failoverPeak}${cap}`;
            } else {
                subInfo = `${TYPE_NAMES[dev.type]} • Pobór: ${dev.powerDrawW}W`;
            }
        }

        const shortName = dev.name.length > 22 ? dev.name.slice(0, 21) + "…" : dev.name;
        const accent = TYPE_ACCENTS[dev.type] || "#3b82f6";

        nodesSvg += `
            <g class="topo-node" data-node-id="${dev.id}" transform="translate(${p.x}, ${p.y})">
                <rect width="${NODE_W}" height="${NODE_H}" rx="8"
                      fill="${bgFill}" stroke="${borderColor}" stroke-width="2" ${strokeDash} />
                <rect width="6" height="${NODE_H}" rx="3" fill="${accent}" />
                <text x="14" y="24" fill="#f8fafc" font-size="12" font-weight="700" font-family="Segoe UI, sans-serif">
                    ${escapeHtml(shortName)}
                </text>
                <text x="14" y="42" fill="#94a3b8" font-size="10.5" font-family="Segoe UI, sans-serif">
                    ${escapeHtml(subInfo)}
                </text>
                <text x="14" y="57" fill="#64748b" font-size="9.5" font-family="monospace">
                    ID: ${dev.id}${isSimActive && isAlive && dev.type === 0 ? " • ✓ ONLINE" : ""}
                </text>
                ${badgeText ? `
                    <rect x="${NODE_W - 84}" y="-10" width="80" height="18" rx="9" fill="${badgeColor}" />
                    <text x="${NODE_W - 44}" y="2" text-anchor="middle" fill="#fff" font-size="9" font-weight="700">${badgeText}</text>
                ` : ""}
            </g>
        `;
    }

    canvas.innerHTML = `
        <svg width="${svgW}" height="${svgH}" viewBox="0 0 ${svgW} ${svgH}" xmlns="http://www.w3.org/2000/svg">
            ${edgesSvg}
            ${nodesSvg}
        </svg>
    `;

    canvas.querySelectorAll(".topo-node").forEach(el => {
        el.addEventListener("click", () => {
            const id = Number(el.dataset.nodeId);
            topoState.failedNodeId = (topoState.failedNodeId === id) ? null : id;
            window.renderTopology();
        });
    });
};

document.addEventListener("DOMContentLoaded", () => {
    const btnPower = document.getElementById("btnTopoPower");
    const btnNet = document.getElementById("btnTopoNet");
    const btnReset = document.getElementById("btnTopoReset");

    const syncModeButtons = () => {
        btnPower.className = `btn btn-sm ${topoState.mode === "power" ? "btn-primary" : "btn-secondary"}`;
        btnNet.className = `btn btn-sm ${topoState.mode === "network" ? "btn-primary" : "btn-secondary"}`;
    };

    btnPower?.addEventListener("click", () => {
        topoState.mode = "power";
        topoState.failedNodeId = null;
        syncModeButtons();
        window.renderTopology();
    });

    btnNet?.addEventListener("click", () => {
        topoState.mode = "network";
        topoState.failedNodeId = null;
        syncModeButtons();
        window.renderTopology();
    });

    btnReset?.addEventListener("click", () => {
        topoState.failedNodeId = null;
        window.renderTopology();
    });
});