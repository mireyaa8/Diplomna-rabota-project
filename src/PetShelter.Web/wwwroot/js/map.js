// Страницата „Карта“: зарежда приютите и сигналите от /Map/Data и ги показва като маркери.
// Текстовете в прозорчетата се създават с textContent (а не innerHTML), за да не може
// текст от потребител (напр. адрес в сигнал) да се изпълни като HTML/скрипт.
(() => {
    'use strict';

    const container = document.querySelector('[data-map]');
    if (!container) {
        return;
    }

    // Центърът на България — показва се, докато се заредят точките.
    const BULGARIA = { lat: 42.75, lng: 25.4 };

    const COLORS = {
        shelter: { background: '#198754', border: '#0f5132', glyph: '#ffffff' },
        New: { background: '#fd7e14', border: '#984c0c', glyph: '#ffffff' },
        InProgress: { background: '#0d6efd', border: '#084298', glyph: '#ffffff' },
    };

    function element(tag, className, text) {
        const node = document.createElement(tag);
        if (className) {
            node.className = className;
        }
        if (text !== undefined && text !== null) {
            node.textContent = text;
        }
        return node;
    }

    function link(href, text) {
        const a = element('a', 'fw-semibold', text);
        a.href = href;
        return a;
    }

    function shelterContent(shelter) {
        const box = element('div', 'map-info');
        box.append(element('div', 'fw-bold', shelter.name));
        box.append(element('div', 'small text-muted', `${shelter.address}, ${shelter.city}`));
        box.append(element('div', 'small mb-1', `Животни за осиновяване: ${shelter.availableAnimals}`));
        box.append(link(shelter.url, 'Виж животните →'));
        return box;
    }

    function reportContent(report) {
        const box = element('div', 'map-info');
        const image = element('img', 'map-info-image rounded mb-2');
        image.src = report.imageUrl;
        image.alt = `Снимка към сигнал №${report.id}`;
        box.append(image);
        box.append(element('div', 'fw-bold', `Сигнал №${report.id} · ${report.statusText}`));
        box.append(element('div', 'small', report.species || 'Неизвестен вид'));
        if (report.address) {
            box.append(element('div', 'small', report.address));
        }
        box.append(element('div', 'small text-muted mb-1', report.createdOn));
        if (report.url) {
            box.append(link(report.url, 'Отвори сигнала →'));
        }
        return box;
    }

    async function init() {
        const { Map, InfoWindow } = await google.maps.importLibrary('maps');
        const { AdvancedMarkerElement, PinElement } = await google.maps.importLibrary('marker');

        container.querySelector('[data-map-loading]')?.remove();

        const map = new Map(container, {
            center: BULGARIA,
            zoom: 7,
            mapId: container.dataset.mapId,
            streetViewControl: false,
        });
        const info = new InfoWindow();
        const markers = { shelter: [], New: [], InProgress: [] };
        const bounds = new google.maps.LatLngBounds();

        function addMarker(kind, position, title, glyph, content) {
            const colors = COLORS[kind];
            const pin = new PinElement({
                background: colors.background,
                borderColor: colors.border,
                glyphColor: colors.glyph,
                glyphText: glyph,
            });
            const marker = new AdvancedMarkerElement({ map, position, title, content: pin, gmpClickable: true });
            marker.addEventListener('gmp-click', () => {
                info.setContent(content());
                info.open({ map, anchor: marker });
            });
            markers[kind].push(marker);
            bounds.extend(position);
        }

        let data;
        try {
            const response = await fetch(container.dataset.mapUrl, { headers: { Accept: 'application/json' } });
            data = await response.json();
        } catch {
            container.prepend(element('p', 'alert alert-danger m-3', 'Точките не можаха да се заредят. Опитайте отново.'));
            return;
        }

        for (const shelter of data.shelters) {
            addMarker('shelter', { lat: shelter.lat, lng: shelter.lng }, shelter.name, 'П', () => shelterContent(shelter));
        }

        for (const report of data.reports) {
            if (markers[report.status]) {
                addMarker(report.status, { lat: report.lat, lng: report.lng }, `Сигнал №${report.id}`, '!', () => reportContent(report));
            }
        }

        if (!bounds.isEmpty()) {
            map.fitBounds(bounds, 48);
        }

        // Броячи и филтри (отметките над картата).
        for (const [kind, list] of Object.entries(markers)) {
            const counter = document.querySelector(`[data-map-count="${kind}"]`);
            if (counter) {
                counter.textContent = `(${list.length})`;
            }
        }

        document.querySelectorAll('[data-map-filter]').forEach((checkbox) => {
            checkbox.addEventListener('change', () => {
                for (const marker of markers[checkbox.dataset.mapFilter] || []) {
                    marker.map = checkbox.checked ? map : null;
                }
                info.close();
            });
        });
    }

    document.addEventListener('petshelter:maps-ready', () => {
        init().catch(() => {
            container.replaceChildren(element('p', 'alert alert-danger m-3',
                'Картата не можа да се зареди. Проверете ключа за Google Maps.'));
        });
    });
})();
