// Избор на място върху Google карта: щракване или влачене на маркера попълва полетата
// за географска ширина и дължина; промяна на полетата (на ръка или от „Моето местоположение“)
// мести маркера. Използва се във формата за сигнал и във формата за приют.
(() => {
    'use strict';

    const container = document.querySelector('[data-location-picker]');
    if (!container) {
        return;
    }

    const latInput = document.querySelector(container.dataset.latInput);
    const lngInput = document.querySelector(container.dataset.lngInput);
    const BULGARIA = { lat: 42.75, lng: 25.4 };

    function readPosition() {
        const lat = parseFloat(latInput.value);
        const lng = parseFloat(lngInput.value);
        return Number.isFinite(lat) && Number.isFinite(lng) && Math.abs(lat) <= 90 && Math.abs(lng) <= 180
            ? { lat, lng }
            : null;
    }

    function writePosition(position) {
        latInput.value = position.lat.toFixed(6);
        lngInput.value = position.lng.toFixed(6);
        // Скрива грешката от валидацията, ако полетата са били празни.
        latInput.dispatchEvent(new Event('blur'));
        lngInput.dispatchEvent(new Event('blur'));
    }

    async function init() {
        const { Map } = await google.maps.importLibrary('maps');
        const { AdvancedMarkerElement } = await google.maps.importLibrary('marker');

        const start = readPosition();
        const map = new Map(container, {
            center: start || BULGARIA,
            zoom: start ? 16 : 7,
            mapId: container.dataset.mapId,
            streetViewControl: false,
            clickableIcons: false,
        });

        const marker = new AdvancedMarkerElement({ map: start ? map : null, position: start, gmpDraggable: true, title: 'Мястото' });

        function place(position, pan) {
            marker.position = position;
            marker.map = map;
            if (pan) {
                map.panTo(position);
                if (map.getZoom() < 15) {
                    map.setZoom(16);
                }
            }
        }

        map.addListener('click', (event) => {
            const position = event.latLng.toJSON();
            place(position, false);
            writePosition(position);
        });

        marker.addListener('dragend', () => {
            const p = marker.position;
            writePosition({ lat: typeof p.lat === 'function' ? p.lat() : p.lat, lng: typeof p.lng === 'function' ? p.lng() : p.lng });
        });

        [latInput, lngInput].forEach((input) => input.addEventListener('change', () => {
            const position = readPosition();
            if (position) {
                place(position, true);
            }
        }));
    }

    document.addEventListener('petshelter:maps-ready', () => {
        init().catch(() => {
            container.classList.add('d-none');
        });
    });
})();
