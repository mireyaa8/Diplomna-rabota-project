// Каталог и форма за животно: показва само породите на избрания вид.

(function () {
    'use strict';

    const speciesSelect = document.querySelector('[data-species-select]');
    const breedSelect = document.querySelector('[data-breed-select]');

    if (!speciesSelect || !breedSelect) {
        return;
    }

    function filterBreeds() {
        const speciesId = speciesSelect.value;

        Array.from(breedSelect.options).forEach((option) => {
            if (!option.value) {
                return; // празната стойност („Всички“ / „Неизвестна“) остава винаги видима
            }

            const matches = !speciesId || option.dataset.species === speciesId;
            option.hidden = !matches;

            // Ако избраната порода не е от този вид, изчистваме избора.
            if (!matches && option.selected) {
                breedSelect.value = '';
            }
        });
    }

    speciesSelect.addEventListener('change', filterBreeds);
    filterBreeds();
})();
