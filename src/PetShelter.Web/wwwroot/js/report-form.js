// Формата „Подай сигнал“: преглед на снимката и попълване на координатите
// от местоположението на устройството. Файлът е отделен, защото Content Security Policy
// забранява вградените скриптове.
(() => {
    'use strict';

    // ---------- Преглед на избраната снимка ----------
    // Използваме FileReader (data: адрес), защото CSP позволява само 'self' и data: за снимки.
    const photoInput = document.querySelector('[data-photo-input]');
    const preview = document.querySelector('[data-photo-preview]');

    if (photoInput && preview) {
        photoInput.addEventListener('change', () => {
            const file = photoInput.files && photoInput.files[0];
            if (!file || !file.type.startsWith('image/')) {
                preview.classList.add('d-none');
                return;
            }

            const reader = new FileReader();
            reader.addEventListener('load', () => {
                preview.src = reader.result;
                preview.classList.remove('d-none');
            });
            reader.readAsDataURL(file);
        });
    }

    // ---------- Моето местоположение ----------
    const locateButton = document.querySelector('[data-locate-button]');
    const status = document.querySelector('[data-locate-status]');
    const latitude = document.querySelector('[data-latitude]');
    const longitude = document.querySelector('[data-longitude]');

    if (!locateButton || !latitude || !longitude) {
        return;
    }

    if (!('geolocation' in navigator)) {
        locateButton.disabled = true;
        status.textContent = 'Браузърът не поддържа определяне на местоположението. Въведете координатите ръчно.';
        return;
    }

    locateButton.addEventListener('click', () => {
        locateButton.disabled = true;
        status.textContent = 'Определяне на местоположението…';

        navigator.geolocation.getCurrentPosition(
            (position) => {
                latitude.value = position.coords.latitude.toFixed(6);
                longitude.value = position.coords.longitude.toFixed(6);
                // Казваме на другите скриптове (напр. картата), че мястото е сменено.
                latitude.dispatchEvent(new Event('change', { bubbles: true }));
                status.textContent = `Местоположението е определено с точност около ${Math.round(position.coords.accuracy)} м.`;
                locateButton.disabled = false;
            },
            () => {
                status.textContent = 'Не успяхме да определим местоположението. Разрешете достъпа или въведете координатите ръчно.';
                locateButton.disabled = false;
            },
            { enableHighAccuracy: true, timeout: 15000 });
    });
})();
