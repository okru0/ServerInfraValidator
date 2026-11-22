const SLOT_HEIGHT = 22;
const TYPE_NAMES = {
    0: "Server",
    1: "Switch",
    2: "PDU",
    3: "UPS",
    4: "Router"
};

let state = {
    datacenters: [],
    racks: [],
    currentRackId: null,
    currentRack: null,
    currentSpof: null,
    powerConnections: [],
    networkConnections: [],
    selectedDeviceId: null,
    templates: []
};

// --- POMOCNIKI API I UI ---
async function apiFetch(url, options = {}) {
    const res = await fetch(url, {
        headers: { "Content-Type": "application/json", ...(options.headers || {}) },
        ...options
    });

    const text = await res.text();
    let data = null;
    try {
        data = text ? JSON.parse(text) : null;
    } catch {
        data = text;
    }

    if (!res.ok) {
        let msg = typeof data === "string" && data ? data : (data?.title || `Błąd HTTP ${res.status}`);
        if (data?.errors) {
            msg = Object.values(data.errors).flat().join(" ");
        }
        throw new Error(msg);
    }
    return data;
}

function showToast(message, isError = false) {
    const container = document.getElementById("toastContainer");
    const el = document.createElement("div");
    el.className = `toast ${isError ? "err" : "ok"}`;
    el.textContent = message;
    container.appendChild(el);
    setTimeout(() => el.remove(), 3500);
}

function escapeHtml(str) {
    return String(str ?? "")
        .replaceAll("&", "&amp;")
        .replaceAll("<", "&lt;")
        .replaceAll(">", "&gt;")
        .replaceAll('"', "&quot;");
}

function switchTab(tabId) {
    document.querySelectorAll(".tab-btn").forEach(b => b.classList.toggle("active", b.dataset.tab === tabId));
    document.querySelectorAll(".tab-content").forEach(c => c.classList.toggle("active", c.id === tabId));
}

function updateMaxOutVisibility() {
    const type = Number(document.getElementById("devType").value);
    const isPowerProvider = type === 2 || type === 3;
    document.getElementById("maxOutGroup").classList.toggle("hidden", !isPowerProvider);
    if (!isPowerProvider) {
        document.getElementById("devMaxOutW").value = 0;
    }
}

function updateTplMaxOutVisibility() {
    const tplTypeEl = document.getElementById("tplType");
    const tplGroupEl = document.getElementById("tplMaxOutGroup");
    if (!tplTypeEl || !tplGroupEl) return;

    const type = Number(tplTypeEl.value);
    const isPowerProvider = type === 2 || type === 3;
    tplGroupEl.classList.toggle("hidden", !isPowerProvider);
    if (!isPowerProvider) {
        document.getElementById("tplMaxOutW").value = 0;
    }
}

// --- ŁADOWANIE DANYCH ---
async function loadAll(preferredRackId = null) {
    try {
        const [datacenters, racks, powerConns, netConns, templates] = await Promise.all([
            apiFetch("/api/Datacenters"),
            apiFetch("/api/Racks"),
            apiFetch("/api/Connections/power"),
            apiFetch("/api/Connections/network"),
            apiFetch("/api/DeviceTemplates")
        ]);

        state.datacenters = datacenters;
        state.racks = racks;
        state.powerConnections = powerConns;
        state.networkConnections = netConns;
        state.templates = templates;

        renderRackSelector();
        renderCatalog();

        if (racks.length === 0) {
            state.currentRackId = null;
            state.currentRack = null;
            state.currentSpof = null;
            renderEmptyWorkspace();
            return;
        }

        const targetId = preferredRackId ?? state.currentRackId;
        const exists = racks.some(r => r.rackId === targetId);
        state.currentRackId = exists ? targetId : racks[0].rackId;
        document.getElementById("rackSelect").value = state.currentRackId;

        await loadCurrentRackDetails();
    } catch (err) {
        showToast(`Błąd ładowania danych: ${err.message}`, true);
    }
}

async function loadCurrentRackDetails() {
    if (!state.currentRackId) return;

    const [rack, spof, powerConns, netConns] = await Promise.all([
        apiFetch(`/api/Racks/${state.currentRackId}`),
        apiFetch(`/api/Spof/analyze-rack/${state.currentRackId}`),
        apiFetch("/api/Connections/power"),
        apiFetch("/api/Connections/network")
    ]);

    state.currentRack = rack;
    state.currentSpof = spof;
    state.powerConnections = powerConns;
    state.networkConnections = netConns;

    renderRackChassis();
    renderMetrics();
    renderSpofReport();
    renderCablesTab();
    window.renderTopology?.();
    window.renderFloorPlan?.();
}

async function reloadTemplates() {
    state.templates = await apiFetch("/api/DeviceTemplates");
    renderCatalog();
}

// --- RENDEROWANIE UI ---
function renderRackSelector() {
    const select = document.getElementById("rackSelect");
    if (state.racks.length === 0) {
        select.innerHTML = `<option value="">Brak szaf</option>`;
        return;
    }
    select.innerHTML = state.racks
        .map(r => `<option value="${r.rackId}">${escapeHtml(r.name)} (${r.capacityU}U)</option>`)
        .join("");
}

function renderEmptyWorkspace() {
    document.getElementById("rackTitle").textContent = "Brak wybranej szafy";
    document.getElementById("btnDeleteRack").classList.add("hidden");
    document.getElementById("rackChassis").innerHTML =
        `<div class="empty-state">Baza jest pusta. Kliknij <strong>Załaduj dane Demo</strong> lub <strong>+ Nowa szafa</strong>.</div>`;
    updateBar("metricUVal", "metricUBar", 0, 0, "U");
    updateBar("metricPowerVal", "metricPowerBar", 0, 0, "W");
    updateBar("metricWeightVal", "metricWeightBar", 0, 0, "kg");
    updateBar("metricBtuVal", "metricBtuBar", 0, 0, "BTU/h");
    document.getElementById("spofStatusBanner").className = "status-banner neutral";
    document.getElementById("spofStatusBanner").textContent = "Wybierz szafę, aby uruchomić analizę redundancji.";
    document.getElementById("spofPowerSection").classList.add("hidden");
    document.getElementById("spofDeviceReports").innerHTML = "";
    document.getElementById("spofBadge").className = "badge badge-neutral";
    document.getElementById("spofBadge").textContent = "0";
    window.renderTopology?.();
    window.renderFloorPlan?.();
}

function renderRackChassis() {
    const rack = state.currentRack;
    const spof = state.currentSpof;

    document.getElementById("rackTitle").textContent = `${rack.name} (${rack.capacityU}U)`;
    document.getElementById("btnDeleteRack").classList.remove("hidden");

    const spofServerIds = new Set(
        (spof?.deviceReports || []).filter(r => !r.isRedundant).map(r => r.deviceId)
    );

    let labelsHtml = "";
    let slotsHtml = "";
    for (let u = rack.capacityU; u >= 1; u--) {
        labelsHtml += `<div class="u-label">U${u}</div>`;
        slotsHtml += `<div class="u-slot" data-u="${u}" title="Kliknij, aby zamontować urządzenie od U${u}"></div>`;
    }

    let devicesHtml = "";
    for (const dev of rack.devices) {
        const endU = dev.startU + dev.heightInU - 1;
        const topIndex = rack.capacityU - endU;
        const topPx = topIndex * SLOT_HEIGHT + 1;
        const heightPx = dev.heightInU * SLOT_HEIGHT - 2;

        const isSelected = dev.id === state.selectedDeviceId;
        const hasSpof = spofServerIds.has(dev.id);
        const powerInfo = dev.type === 2 || dev.type === 3
            ? `max ${dev.maxOutputPowerW}W`
            : `${dev.powerDrawW}W`;

        devicesHtml += `
            <div class="device-block type-${dev.type} ${isSelected ? "selected" : ""} ${hasSpof ? "has-spof" : ""}"
                 data-device-id="${dev.id}"
                 style="top:${topPx}px; height:${heightPx}px;"
                 title="${escapeHtml(dev.name)} (${TYPE_NAMES[dev.type]}, U${dev.startU}-U${endU}, ${dev.weightKg}kg)">
                <span class="device-title">${hasSpof ? "⚠ " : ""}${escapeHtml(dev.name)}</span>
                <span class="device-meta">${dev.heightInU}U • ${powerInfo}</span>
            </div>
        `;
    }

    document.getElementById("rackChassis").innerHTML = `
        <div class="rack-grid">
            <div>${labelsHtml}</div>
            <div class="rack-slots-area">${slotsHtml}${devicesHtml}</div>
        </div>
    `;

    document.querySelectorAll(".u-slot").forEach(slot => {
        slot.addEventListener("click", () => {
            resetDeviceForm();
            document.getElementById("devStartU").value = slot.dataset.u;
            switchTab("tab-devices");
            document.getElementById("devName").focus();
        });
    });

    document.querySelectorAll(".device-block").forEach(block => {
        block.addEventListener("click", (e) => {
            e.stopPropagation();
            const devId = Number(block.dataset.deviceId);
            const dev = state.currentRack.devices.find(d => d.id === devId);
            if (dev) openDeviceForEdit(dev);
        });
    });
}

function updateBar(valId, barId, used, max, unit) {
    document.getElementById(valId).textContent = `${used} / ${max} ${unit}`;
    const bar = document.getElementById(barId);
    const pct = max > 0 ? Math.min(100, (used / max) * 100) : 0;
    bar.style.width = `${pct}%`;
    bar.classList.remove("warn", "danger");
    if (pct >= 90) bar.classList.add("danger");
    else if (pct >= 75) bar.classList.add("warn");
}

function renderMetrics() {
    const r = state.currentRack;
    updateBar("metricUVal", "metricUBar", r.usedU, r.capacityU, "U");
    updateBar("metricPowerVal", "metricPowerBar", r.usedPowerW, r.maxPowerCapacityW, "W");
    updateBar("metricWeightVal", "metricWeightBar", r.usedWeightKg, r.maxWeightKg, "kg");
    updateBar("metricBtuVal", "metricBtuBar", Math.round(r.heatOutputBtu), Math.round(r.maxCoolingCapacityBtu), "BTU/h");
}

function renderSpofReport() {
    const report = state.currentSpof;
    const banner = document.getElementById("spofStatusBanner");
    const badge = document.getElementById("spofBadge");
    const powerSection = document.getElementById("spofPowerSection");
    const powerList = document.getElementById("spofPowerWarnings");
    const devicesContainer = document.getElementById("spofDeviceReports");

    const totalIssues = report.powerLoadWarnings.length +
        report.deviceReports.reduce((acc, d) => acc + d.warnings.length, 0);

    badge.textContent = totalIssues;
    badge.className = `badge ${totalIssues === 0 ? "badge-ok" : "badge-err"}`;

    if (report.totalServersChecked === 0 && report.powerLoadWarnings.length === 0) {
        banner.className = "status-banner neutral";
        banner.textContent = "W tej szafie nie zamontowano jeszcze żadnych serwerów do audytu SPOF.";
    } else if (report.isHealthy) {
        banner.className = "status-banner ok";
        banner.textContent = `✓ Architektura szafy jest w pełni redundantna (sprawdzono serwerów: ${report.totalServersChecked}, brak SPOF i przeciążeń N-1).`;
    } else {
        banner.className = "status-banner err";
        banner.textContent = `⚠ Wykryto problemy niezawodnościowe: ${report.serversWithSpof}/${report.totalServersChecked} serwerów posiada SPOF, ostrzeżenia zasilania N-1: ${report.powerLoadWarnings.length}.`;
    }

    if (report.powerLoadWarnings.length > 0) {
        powerSection.classList.remove("hidden");
        powerList.innerHTML = report.powerLoadWarnings.map(w => `<li>${escapeHtml(w)}</li>`).join("");
    } else {
        powerSection.classList.add("hidden");
        powerList.innerHTML = "";
    }

    if (report.deviceReports.length === 0) {
        devicesContainer.innerHTML = `<div class="muted">Brak serwerów w szafie.</div>`;
        return;
    }

    devicesContainer.innerHTML = report.deviceReports.map(dr => `
        <div class="server-report-card ${dr.isRedundant ? "ok" : "err"}">
            <div class="server-report-head">
                <span>${escapeHtml(dr.deviceName)} (ID: ${dr.deviceId})</span>
                <span>${dr.isRedundant ? "✓ Redundantny (2N)" : `✕ Błędów: ${dr.warnings.length}`}</span>
            </div>
            ${dr.isRedundant
                ? `<div class="muted">Pełna redundancja zasilania i sieci (brak pojedynczych punktów awarii).</div>`
                : `<ul class="server-warnings">${dr.warnings.map(w => `<li>${escapeHtml(w)}</li>`).join("")}</ul>`
            }
        </div>
    `).join("");
}

function renderCablesTab() {
    const rackDevices = state.currentRack?.devices || [];
    const rackDevIds = new Set(rackDevices.map(d => d.id));

    const allOptions = rackDevices
        .map(d => `<option value="${d.id}">${escapeHtml(d.name)} (${TYPE_NAMES[d.type]})</option>`)
        .join("");

    const powerProviders = rackDevices
        .filter(d => d.type === 2 || d.type === 3)
        .map(d => `<option value="${d.id}">${escapeHtml(d.name)} (${TYPE_NAMES[d.type]})</option>`)
        .join("");

    const netTargets = rackDevices
        .filter(d => d.type === 1 || d.type === 4)
        .map(d => `<option value="${d.id}">${escapeHtml(d.name)} (${TYPE_NAMES[d.type]})</option>`)
        .join("");

    document.getElementById("powerConsumer").innerHTML = allOptions || `<option value="">Brak urządzeń</option>`;
    document.getElementById("powerProvider").innerHTML = powerProviders || `<option value="">Brak PDU/UPS</option>`;
    document.getElementById("netSource").innerHTML = allOptions || `<option value="">Brak urządzeń</option>`;
    document.getElementById("netTarget").innerHTML = netTargets || `<option value="">Brak Switchy/Routerów</option>`;

    const rackPowerConns = state.powerConnections.filter(
        c => rackDevIds.has(c.consumerDeviceId) || rackDevIds.has(c.providerDeviceId)
    );
    const rackNetConns = state.networkConnections.filter(
        c => rackDevIds.has(c.sourceDeviceId) || rackDevIds.has(c.targetDeviceId)
    );

    const powerListEl = document.getElementById("powerConnectionsList");
    powerListEl.innerHTML = rackPowerConns.length
        ? rackPowerConns.map(c => `
            <li>
                <span><strong>${escapeHtml(c.consumerDevice?.name || c.consumerDeviceId)}</strong> [${escapeHtml(c.psuIdentifier)}] → <strong>${escapeHtml(c.providerDevice?.name || c.providerDeviceId)}</strong></span>
                <button class="btn btn-danger btn-sm" onclick="deletePowerConn(${c.id})">Odepnij</button>
            </li>`).join("")
        : `<li class="muted">Brak połączeń zasilania w tej szafie.</li>`;

    const netListEl = document.getElementById("networkConnectionsList");
    netListEl.innerHTML = rackNetConns.length
        ? rackNetConns.map(c => `
            <li>
                <span><strong>${escapeHtml(c.sourceDevice?.name || c.sourceDeviceId)}</strong> [${escapeHtml(c.portInfo)}] → <strong>${escapeHtml(c.targetDevice?.name || c.targetDeviceId)}</strong></span>
                <button class="btn btn-danger btn-sm" onclick="deleteNetConn(${c.id})">Odepnij</button>
            </li>`).join("")
        : `<li class="muted">Brak połączeń sieciowych w tej szafie.</li>`;
}

// --- KATALOG SPRZĘTU ---
function applyTemplateToDeviceForm(tpl) {
    document.getElementById("devName").value = `${tpl.manufacturer} ${tpl.modelName}`;
    document.getElementById("devType").value = tpl.type;
    document.getElementById("devHeightU").value = tpl.heightInU;
    document.getElementById("devPowerW").value = tpl.powerDrawW;
    document.getElementById("devWeightKg").value = tpl.weightKg;
    document.getElementById("devMaxOutW").value = tpl.maxOutputPowerW;
    updateMaxOutVisibility();
}

function renderCatalog() {
    const select = document.getElementById("templateSelect");
    if (select) {
        select.innerHTML = `<option value="">— Wybierz model z katalogu (${state.templates.length}) —</option>` +
            state.templates.map(t => {
                const pwr = (t.type === 2 || t.type === 3) ? `max ${t.maxOutputPowerW}W` : `${t.powerDrawW}W`;
                return `<option value="${t.id}">[${TYPE_NAMES[t.type]}] ${escapeHtml(t.manufacturer)} ${escapeHtml(t.modelName)} (${t.heightInU}U, ${pwr}, ${t.weightKg}kg)</option>`;
            }).join("");
    }

    const filterEl = document.getElementById("catalogFilterType");
    const listEl = document.getElementById("catalogList");
    if (!filterEl || !listEl) return;

    const filterVal = filterEl.value;
    const filtered = filterVal === "all"
        ? state.templates
        : state.templates.filter(t => String(t.type) === filterVal);

    if (filtered.length === 0) {
        listEl.innerHTML = `<div class="empty-state">Brak modeli w tej kategorii. Kliknij <strong>Załaduj domyślne modele (17)</strong> lub dodaj własny.</div>`;
        return;
    }

    listEl.innerHTML = filtered.map(t => {
        const pwr = (t.type === 2 || t.type === 3)
            ? `Moc wyj.: ${t.maxOutputPowerW}W`
            : `Pobór: ${t.powerDrawW}W`;
        return `
            <div class="catalog-item type-${t.type}" style="background: var(--surface-2);">
                <div class="catalog-item-info">
                    <span class="catalog-item-title">${escapeHtml(t.manufacturer)} ${escapeHtml(t.modelName)} <span class="muted">(${TYPE_NAMES[t.type]})</span></span>
                    <span class="catalog-item-specs">${t.heightInU}U • ${pwr} • ${t.weightKg} kg${t.description ? " • " + escapeHtml(t.description) : ""}</span>
                </div>
                <div class="catalog-item-actions">
                    <button class="btn btn-primary btn-sm" onclick="useTemplate(${t.id})">Użyj</button>
                    <button class="btn btn-danger btn-sm" onclick="deleteTemplate(${t.id})">Usuń</button>
                </div>
            </div>
        `;
    }).join("");
}

window.useTemplate = (id) => {
    const tpl = state.templates.find(t => t.id === id);
    if (!tpl) return;
    resetDeviceForm();
    applyTemplateToDeviceForm(tpl);
    switchTab("tab-devices");
    showToast(`Wczytano szablon: ${tpl.manufacturer} ${tpl.modelName}`);
};

window.deleteTemplate = async (id) => {
    if (!confirm("Usunąć ten model z katalogu sprzętu?")) return;
    try {
        await apiFetch(`/api/DeviceTemplates/${id}`, { method: "DELETE" });
        showToast("Usunięto model z katalogu.");
        await reloadTemplates();
    } catch (err) {
        showToast(err.message, true);
    }
};

// --- FORMULARZ URZĄDZEŃ ---
function openDeviceForEdit(dev) {
    state.selectedDeviceId = dev.id;
    document.getElementById("devId").value = dev.id;
    document.getElementById("devName").value = dev.name;
    document.getElementById("devType").value = dev.type;
    document.getElementById("devStartU").value = dev.startU;
    document.getElementById("devHeightU").value = dev.heightInU;
    document.getElementById("devPowerW").value = dev.powerDrawW;
    document.getElementById("devWeightKg").value = dev.weightKg;
    document.getElementById("devMaxOutW").value = dev.maxOutputPowerW;
    updateMaxOutVisibility();

    document.getElementById("btnSaveDevice").textContent = "Zapisz zmiany";
    document.getElementById("btnCancelEdit").classList.remove("hidden");
    document.getElementById("btnDeleteDevice").classList.remove("hidden");
    document.getElementById("deviceFormError").classList.add("hidden");

    renderRackChassis();
    switchTab("tab-devices");
}

function resetDeviceForm() {
    state.selectedDeviceId = null;
    document.getElementById("devId").value = "";
    document.getElementById("deviceForm").reset();
    document.getElementById("devStartU").value = 1;
    document.getElementById("devHeightU").value = 2;
    document.getElementById("devPowerW").value = 500;
    document.getElementById("devWeightKg").value = 20;
    document.getElementById("devMaxOutW").value = 0;
    updateMaxOutVisibility();

    document.getElementById("btnSaveDevice").textContent = "Zamontuj w szafie";
    document.getElementById("btnCancelEdit").classList.add("hidden");
    document.getElementById("btnDeleteDevice").classList.add("hidden");
    document.getElementById("deviceFormError").classList.add("hidden");

    if (state.currentRack) renderRackChassis();
}

// --- AKCJE USUWANIA KABLI ---
window.deletePowerConn = async (id) => {
    try {
        await apiFetch(`/api/Connections/power/${id}`, { method: "DELETE" });
        showToast("Odłączono kabel zasilający.");
        await loadCurrentRackDetails();
    } catch (err) {
        showToast(err.message, true);
    }
};

window.deleteNetConn = async (id) => {
    try {
        await apiFetch(`/api/Connections/network/${id}`, { method: "DELETE" });
        showToast("Odłączono kabel sieciowy.");
        await loadCurrentRackDetails();
    } catch (err) {
        showToast(err.message, true);
    }
};

// --- ZDARZENIA DOM ---
document.addEventListener("DOMContentLoaded", () => {
    updateMaxOutVisibility();
    updateTplMaxOutVisibility();

    document.querySelectorAll(".tab-btn").forEach(btn => {
        btn.addEventListener("click", () => switchTab(btn.dataset.tab));
    });

    document.getElementById("rackSelect").addEventListener("change", async (e) => {
        state.currentRackId = Number(e.target.value);
        resetDeviceForm();
        await loadCurrentRackDetails();
    });

    document.getElementById("btnSeedDemo").addEventListener("click", async () => {
        if (!confirm("To wyczyści obecne dane w bazie i wgra dwie przykładowe szafy (A: wzorcową 2N oraz B: z błędami SPOF i N-1). Kontynuować?")) {
            return;
        }
        try {
            const res = await apiFetch("/api/Demo/seed", { method: "POST" });
            showToast("Załadowano przykładową infrastrukturę demo.");
            resetDeviceForm();
            await loadAll(res.rackB_Id);
            switchTab("tab-spof");
        } catch (err) {
            showToast(err.message, true);
        }
    });

    const rackModal = document.getElementById("rackModal");
    document.getElementById("btnNewRack").addEventListener("click", () => rackModal.classList.remove("hidden"));
    document.getElementById("btnCloseRackModal").addEventListener("click", () => rackModal.classList.add("hidden"));

    document.getElementById("rackForm").addEventListener("submit", async (e) => {
        e.preventDefault();
        try {
            let dcId = state.datacenters[0]?.id ?? state.datacenters[0]?.ID;
            if (!dcId) {
                const newDc = await apiFetch("/api/Datacenters", {
                    method: "POST",
                    body: JSON.stringify({ name: "Serwerownia Główna", location: "Wrocław" })
                });
                dcId = newDc.id ?? newDc.ID;
            }

            const spot = window.findFreeRackSpot?.(0.6, 1.0) || { x: 0.5, y: 1.0 };

            const newRack = await apiFetch("/api/Racks", {
                method: "POST",
                body: JSON.stringify({
                    datacenterId: dcId,
                    name: document.getElementById("newRackName").value.trim(),
                    capacityU: Number(document.getElementById("newRackCapU").value),
                    maxPowerCapacityW: Number(document.getElementById("newRackMaxW").value),
                    maxWeightKg: Number(document.getElementById("newRackMaxKg").value),
                    maxCoolingCapacityBtu: Number(document.getElementById("newRackMaxBtu").value),
                    widthM: 0.6,
                    depthM: 1.0,
                    posXM: spot.x,
                    posYM: spot.y,
                    rotationDeg: 0
                })
            });

            rackModal.classList.add("hidden");
            document.getElementById("rackForm").reset();
            showToast(`Utworzono szafę '${newRack.name}'.`);
            await loadAll(newRack.rackId);
        } catch (err) {
            showToast(err.message, true);
        }
    });

    document.getElementById("btnDeleteRack").addEventListener("click", async () => {
        if (!state.currentRack) return;
        if (!confirm(`Usunąć szafę '${state.currentRack.name}' wraz ze wszystkimi urządzeniami i kablami?`)) return;
        try {
            await apiFetch(`/api/Racks/${state.currentRackId}`, { method: "DELETE" });
            showToast("Usunięto szafę.");
            resetDeviceForm();
            await loadAll();
        } catch (err) {
            showToast(err.message, true);
        }
    });

    document.getElementById("devType").addEventListener("change", updateMaxOutVisibility);

    // Katalog sprzętu
    document.getElementById("tplType")?.addEventListener("change", updateTplMaxOutVisibility);
    document.getElementById("catalogFilterType")?.addEventListener("change", renderCatalog);

    document.getElementById("btnApplyTemplate")?.addEventListener("click", () => {
        const id = Number(document.getElementById("templateSelect").value);
        const tpl = state.templates.find(t => t.id === id);
        if (!tpl) return showToast("Wybierz najpierw model z listy.", true);
        applyTemplateToDeviceForm(tpl);
        showToast(`Wczytano parametry: ${tpl.manufacturer} ${tpl.modelName}`);
    });

    document.getElementById("btnSaveAsTemplate")?.addEventListener("click", async () => {
        const fullName = document.getElementById("devName").value.trim();
        if (!fullName) return showToast("Wpisz najpierw nazwę urządzenia.", true);
        const parts = fullName.split(" ");
        const manufacturer = parts.length > 1 ? parts[0] : "Własny";
        const modelName = parts.length > 1 ? parts.slice(1).join(" ") : fullName;

        try {
            await apiFetch("/api/DeviceTemplates", {
                method: "POST",
                body: JSON.stringify({
                    manufacturer,
                    modelName,
                    type: Number(document.getElementById("devType").value),
                    heightInU: Number(document.getElementById("devHeightU").value),
                    powerDrawW: Number(document.getElementById("devPowerW").value),
                    weightKg: Number(document.getElementById("devWeightKg").value),
                    maxOutputPowerW: Number(document.getElementById("devMaxOutW").value),
                    description: "Zapisano z formularza montażu"
                })
            });
            showToast(`Zapisano '${fullName}' w katalogu sprzętu.`);
            await reloadTemplates();
        } catch (err) {
            showToast(err.message, true);
        }
    });

    document.getElementById("btnSeedTemplates")?.addEventListener("click", async () => {
        try {
            const res = await apiFetch("/api/DeviceTemplates/seed-defaults", { method: "POST" });
            showToast(res.message);
            await reloadTemplates();
        } catch (err) {
            showToast(err.message, true);
        }
    });

    document.getElementById("catalogForm")?.addEventListener("submit", async (e) => {
        e.preventDefault();
        try {
            await apiFetch("/api/DeviceTemplates", {
                method: "POST",
                body: JSON.stringify({
                    manufacturer: document.getElementById("tplManufacturer").value.trim(),
                    modelName: document.getElementById("tplModel").value.trim(),
                    type: Number(document.getElementById("tplType").value),
                    heightInU: Number(document.getElementById("tplHeightU").value),
                    powerDrawW: Number(document.getElementById("tplPowerW").value),
                    weightKg: Number(document.getElementById("tplWeightKg").value),
                    maxOutputPowerW: Number(document.getElementById("tplMaxOutW").value),
                    description: document.getElementById("tplDesc").value.trim() || null
                })
            });
            document.getElementById("catalogForm").reset();
            updateTplMaxOutVisibility();
            showToast("Dodano nowy model do katalogu.");
            await reloadTemplates();
        } catch (err) {
            showToast(err.message, true);
        }
    });

    // Zapis / edycja urządzenia
    document.getElementById("deviceForm").addEventListener("submit", async (e) => {
        e.preventDefault();
        if (!state.currentRackId) {
            showToast("Najpierw wybierz lub utwórz szafę.", true);
            return;
        }

        const errEl = document.getElementById("deviceFormError");
        errEl.classList.add("hidden");

        const editId = document.getElementById("devId").value;
        const payload = {
            rackId: state.currentRackId,
            name: document.getElementById("devName").value.trim(),
            type: Number(document.getElementById("devType").value),
            startU: Number(document.getElementById("devStartU").value),
            heightInU: Number(document.getElementById("devHeightU").value),
            powerDrawW: Number(document.getElementById("devPowerW").value),
            weightKg: Number(document.getElementById("devWeightKg").value),
            maxOutputPowerW: Number(document.getElementById("devMaxOutW").value)
        };

        try {
            if (editId) {
                await apiFetch(`/api/Devices/${editId}`, { method: "PUT", body: JSON.stringify(payload) });
                showToast("Zaktualizowano urządzenie.");
            } else {
                await apiFetch("/api/Devices/add-to-rack", { method: "POST", body: JSON.stringify(payload) });
                showToast(`Zamontowano '${payload.name}'.`);
            }
            resetDeviceForm();
            await loadCurrentRackDetails();
        } catch (err) {
            errEl.textContent = err.message;
            errEl.classList.remove("hidden");
        }
    });

    document.getElementById("btnCancelEdit").addEventListener("click", resetDeviceForm);

    document.getElementById("btnDeleteDevice").addEventListener("click", async () => {
        const editId = document.getElementById("devId").value;
        if (!editId) return;
        if (!confirm("Usunąć to urządzenie i wszystkie jego połączenia?")) return;
        try {
            await apiFetch(`/api/Devices/${editId}`, { method: "DELETE" });
            showToast("Usunięto urządzenie.");
            resetDeviceForm();
            await loadCurrentRackDetails();
        } catch (err) {
            showToast(err.message, true);
        }
    });

    // Podpinanie kabla zasilającego
    document.getElementById("powerConnForm").addEventListener("submit", async (e) => {
        e.preventDefault();
        const errEl = document.getElementById("powerConnError");
        errEl.classList.add("hidden");

        try {
            await apiFetch("/api/Connections/power", {
                method: "POST",
                body: JSON.stringify({
                    consumerDeviceId: Number(document.getElementById("powerConsumer").value),
                    providerDeviceId: Number(document.getElementById("powerProvider").value),
                    psuIdentifier: document.getElementById("powerPsuId").value.trim()
                })
            });
            showToast("Podłączono kabel zasilający.");
            await loadCurrentRackDetails();
        } catch (err) {
            errEl.textContent = err.message;
            errEl.classList.remove("hidden");
        }
    });

    // Podpinanie kabla sieciowego
    document.getElementById("netConnForm").addEventListener("submit", async (e) => {
        e.preventDefault();
        const errEl = document.getElementById("netConnError");
        errEl.classList.add("hidden");

        try {
            await apiFetch("/api/Connections/network", {
                method: "POST",
                body: JSON.stringify({
                    sourceDeviceId: Number(document.getElementById("netSource").value),
                    targetDeviceId: Number(document.getElementById("netTarget").value),
                    portInfo: document.getElementById("netPortInfo").value.trim()
                })
            });
            showToast("Podłączono kabel sieciowy.");
            await loadCurrentRackDetails();
        } catch (err) {
            errEl.textContent = err.message;
            errEl.classList.remove("hidden");
        }
    });

    loadAll();
});