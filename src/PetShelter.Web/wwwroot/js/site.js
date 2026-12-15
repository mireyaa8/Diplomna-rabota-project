// Общ JavaScript за всички страници.

(function () {
    'use strict';

    // ---------- Анимация при превъртане ----------
    // Елементите с клас .reveal се появяват плавно, когато влязат в екрана.
    const revealElements = document.querySelectorAll('.reveal');

    if ('IntersectionObserver' in window) {
        const observer = new IntersectionObserver((entries) => {
            entries.forEach((entry) => {
                if (entry.isIntersecting) {
                    entry.target.classList.add('is-visible');
                    observer.unobserve(entry.target);
                }
            });
        }, { threshold: 0.15 });

        revealElements.forEach((el) => observer.observe(el));
    } else {
        revealElements.forEach((el) => el.classList.add('is-visible'));
    }

    // ---------- Съгласие за бисквитки ----------
    const consentButton = document.querySelector('#cookieConsent button[data-cookie-string]');

    if (consentButton) {
        consentButton.addEventListener('click', () => {
            document.cookie = consentButton.dataset.cookieString;
            document.getElementById('cookieConsent').remove();
        });
    }

    // ---------- Потвърждение преди опасно действие ----------
    // <form data-confirm="Сигурни ли сте?"> пита преди изпращане. Не използваме onclick="…"
    // в HTML-а, защото Content Security Policy забранява вградените скриптове.
    document.querySelectorAll('form[data-confirm]').forEach((form) => {
        form.addEventListener('submit', (event) => {
            if (!window.confirm(form.dataset.confirm)) {
                event.preventDefault();
            }
        });
    });

    // ---------- Автоматично запазване ----------
    // <select data-autosubmit> изпраща формата си веднага след избор,
    // за да не се налага служителят да натиска „Запази“ за всеки ред.
    document.querySelectorAll('select[data-autosubmit]').forEach((select) => {
        select.addEventListener('change', () => select.form.requestSubmit());
    });
})();

// Google Maps извиква тази функция, когато се зареди (параметърът callback в адреса на скрипта).
// Тя само съобщава на map.js / location-picker.js, че картата е готова за използване.
window.petShelterMapsReady = () => document.dispatchEvent(new Event('petshelter:maps-ready'));
