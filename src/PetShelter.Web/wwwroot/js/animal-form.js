// Форма за животно: показва само полетата за избрания начин на въвеждане на възрастта.

(function () {
    'use strict';

    const fieldset = document.querySelector('[data-age-fieldset]');
    if (!fieldset) {
        return;
    }

    const radios = fieldset.querySelectorAll('input[type="radio"]');
    const groups = fieldset.querySelectorAll('[data-age-mode]');

    function update() {
        const selected = fieldset.querySelector('input[type="radio"]:checked');
        const mode = selected ? selected.value : '';

        groups.forEach((group) => {
            group.hidden = group.dataset.ageMode !== mode;
        });
    }

    radios.forEach((radio) => radio.addEventListener('change', update));
    update();
})();
