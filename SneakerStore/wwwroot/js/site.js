(function () {
    'use strict';

    const onReady = (fn) => {
        if (document.readyState === 'loading') {
            document.addEventListener('DOMContentLoaded', fn);
        } else {
            fn();
        }
    };

    onReady(function () {
        initCatalog();
        initQuantityControls();
        initNumericInputs();
        initPhoneInputs();
        initQuickAdd();
        initToasts();
        initOrderItems();
        initCartForms();
    });

    /* ---------------- Dynamic catalog ---------------- */

    function initCatalog() {
        const panel = document.querySelector('[data-catalog]');
        if (!panel) {
            return;
        }

        const endpoint = panel.getAttribute('data-endpoint') || '/catalog/filter';
        const results = panel.querySelector('[data-catalog-results]');
        const searchInput = panel.querySelector('[data-catalog-search]');
        const clearButton = panel.querySelector('[data-catalog-clear]');
        const sortSelect = panel.querySelector('[data-catalog-sort]');
        const chips = Array.from(panel.querySelectorAll('[data-category]'));
        const countLabel = document.querySelector('[data-product-count]');

        let search = searchInput ? searchInput.value : '';
        let category = chips.find((chip) => chip.classList.contains('chip--active'))?.getAttribute('data-category') || '';
        let sort = sortSelect ? sortSelect.value : 'popular';
        let controller = null;
        let timer = null;

        function toggleClear() {
            if (!clearButton || !searchInput) {
                return;
            }
            clearButton.hidden = searchInput.value.length === 0;
        }

        function updateUrl() {
            const params = new URLSearchParams();
            if (search.trim()) {
                params.set('q', search.trim());
            }
            if (category) {
                params.set('category', category);
            }
            if (sort && sort !== 'popular') {
                params.set('sort', sort);
            }
            const query = params.toString();
            const url = window.location.pathname + (query ? '?' + query : '') + window.location.hash;
            window.history.replaceState({}, '', url);
        }

        function request() {
            if (!results) {
                return;
            }

            if (controller) {
                controller.abort();
            }
            controller = new AbortController();

            const params = new URLSearchParams();
            if (search.trim()) {
                params.set('q', search.trim());
            }
            if (category) {
                params.set('category', category);
            }
            if (sort) {
                params.set('sort', sort);
            }

            results.classList.add('is-loading');

            fetch(endpoint + '?' + params.toString(), {
                signal: controller.signal,
                headers: { 'X-Requested-With': 'XMLHttpRequest' }
            })
                .then((response) => {
                    if (!response.ok) {
                        throw new Error('Catalog request failed: ' + response.status);
                    }
                    return response.text();
                })
                .then((html) => {
                    results.innerHTML = html;
                    results.classList.remove('is-loading');
                    updateUrl();

                    const total = results.querySelector('[data-grid]')?.getAttribute('data-total');
                    if (countLabel && total !== null && total !== undefined) {
                        countLabel.textContent = total;
                    }
                })
                .catch((error) => {
                    if (error.name === 'AbortError') {
                        return;
                    }
                    results.classList.remove('is-loading');
                    console.error(error);
                });
        }

        function scheduleRequest() {
            window.clearTimeout(timer);
            timer = window.setTimeout(request, 260);
        }

        if (searchInput) {
            searchInput.addEventListener('input', function () {
                search = searchInput.value;
                toggleClear();
                scheduleRequest();
            });

            searchInput.addEventListener('keydown', function (event) {
                if (event.key === 'Enter') {
                    event.preventDefault();
                    window.clearTimeout(timer);
                    request();
                }
                if (event.key === 'Escape') {
                    searchInput.value = '';
                    search = '';
                    toggleClear();
                    request();
                }
            });

            toggleClear();
        }

        if (clearButton) {
            clearButton.addEventListener('click', function () {
                if (!searchInput) {
                    return;
                }
                searchInput.value = '';
                search = '';
                toggleClear();
                searchInput.focus();
                request();
            });
        }

        chips.forEach(function (chip) {
            chip.addEventListener('click', function () {
                category = chip.getAttribute('data-category') || '';
                chips.forEach((item) => item.classList.toggle('chip--active', item === chip));
                request();
            });
        });

        if (sortSelect) {
            sortSelect.addEventListener('change', function () {
                sort = sortSelect.value;
                request();
            });
        }

        panel.addEventListener('click', function (event) {
            const reset = event.target.closest('[data-reset-filters]');
            if (reset) {
                search = '';
                category = '';
                sort = 'popular';
                if (searchInput) {
                    searchInput.value = '';
                }
                if (sortSelect) {
                    sortSelect.value = 'popular';
                }
                chips.forEach((item) => item.classList.toggle('chip--active', !item.getAttribute('data-category')));
                toggleClear();
                request();
            }
        });
    }

    /* ---------------- Quantity steppers ---------------- */

    function initQuantityControls() {
        document.querySelectorAll('[data-qty-control]').forEach(function (control) {
            const input = control.querySelector('[data-qty-input]') ||
                control.querySelector('input[type="number"]');
            if (!input) {
                return;
            }

            const max = function () {
                const value = parseInt(input.getAttribute('max'), 10);
                return Number.isFinite(value) && value > 0 ? value : 99;
            };

            const clamp = function (value) {
                const min = parseInt(input.getAttribute('min'), 10) || 1;
                if (!Number.isFinite(value) || value < min) {
                    return min;
                }
                return Math.min(value, max());
            };

            control.querySelector('[data-qty-minus]')?.addEventListener('click', function () {
                input.value = String(clamp((parseInt(input.value, 10) || 1) - 1));
                input.dispatchEvent(new Event('change', { bubbles: true }));
            });

            control.querySelector('[data-qty-plus]')?.addEventListener('click', function () {
                input.value = String(clamp((parseInt(input.value, 10) || 0) + 1));
                input.dispatchEvent(new Event('change', { bubbles: true }));
            });

            input.addEventListener('input', function () {
                if (input.value === '') {
                    return;
                }
                const parsed = parseInt(input.value, 10);
                if (Number.isFinite(parsed) && parsed > max()) {
                    input.value = String(max());
                }
            });

            input.addEventListener('blur', function () {
                input.value = String(clamp(parseInt(input.value, 10) || 1));
            });
        });
    }

    function initNumericInputs() {
        document.querySelectorAll('[data-integer-only]').forEach(function (input) {
            input.addEventListener('input', function () {
                input.value = input.value.replace(/[^\d]/g, '');
            });
            input.addEventListener('keydown', function (event) {
                if (['e', 'E', '+', '-', '.', ','].includes(event.key)) {
                    event.preventDefault();
                }
            });
            input.addEventListener('paste', function (event) {
                const text = (event.clipboardData || window.clipboardData).getData('text');
                if (!/^\d+$/.test(text.trim())) {
                    event.preventDefault();
                }
            });
        });

        document.querySelectorAll('form').forEach(function (form) {
            form.addEventListener('submit', function (event) {
                let invalid = false;
                form.querySelectorAll('input[type="number"]').forEach(function (input) {
                    if (input.value === '' || !/^\d+$/.test(input.value)) {
                        invalid = true;
                        input.setCustomValidity('Введите целое число.');
                        input.reportValidity();
                        input.addEventListener('input', function () {
                            input.setCustomValidity('');
                        }, { once: true });
                    }
                });
                if (invalid) {
                    event.preventDefault();
                }
            });
        });
    }

    function initPhoneInputs() {
        document.querySelectorAll('[data-phone-input]').forEach(function (input) {
            input.addEventListener('input', function () {
                const digits = input.value.replace(/[^\d+]/g, '');
                if (digits !== input.value) {
                    input.value = digits;
                }
            });
        });
    }

    /* ---------------- Quick add popovers ---------------- */

    function initQuickAdd() {
        document.addEventListener('click', function (event) {
            document.querySelectorAll('details.quick-add[open]').forEach(function (details) {
                if (!details.contains(event.target)) {
                    details.removeAttribute('open');
                }
            });
        });

        document.addEventListener('keydown', function (event) {
            if (event.key === 'Escape') {
                document.querySelectorAll('details.quick-add[open]').forEach(function (details) {
                    details.removeAttribute('open');
                });
            }
        });
    }

    /* ---------------- Toasts ---------------- */

    function initToasts() {
        const stack = document.getElementById('toast-stack');
        if (!stack) {
            return;
        }

        document.querySelectorAll('[data-toast]').forEach(function (toast) {
            const close = toast.querySelector('[data-toast-close]');
            const dismiss = function () {
                toast.style.opacity = '0';
                toast.style.transform = 'translateY(8px)';
                window.setTimeout(() => toast.remove(), 180);
            };
            close?.addEventListener('click', dismiss);
            window.setTimeout(dismiss, 6000);
        });
    }

    /* ---------------- Admin order items ---------------- */

    function initOrderItems() {
        const container = document.querySelector('[data-order-items]');
        const template = document.getElementById('order-item-template');
        const addButton = document.querySelector('[data-add-item]');
        if (!container || !template) {
            return;
        }

        let index = container.querySelectorAll('[data-order-item]').length;

        function nextIndex() {
            let candidate = index;
            while (container.querySelector('[name="Items[' + candidate + '].VariantId"]')) {
                candidate++;
            }
            index = candidate + 1;
            return candidate;
        }

        addButton?.addEventListener('click', function () {
            const fragment = template.content.cloneNode(true);
            const row = fragment.querySelector('[data-order-item]');
            const id = nextIndex();
            row.querySelectorAll('[name*="__index__"]').forEach(function (field) {
                field.name = field.name.replace('__index__', String(id));
            });
            container.appendChild(fragment);
            row.querySelector('select')?.focus();
        });

        container.addEventListener('click', function (event) {
            const remove = event.target.closest('[data-remove-item]');
            if (!remove) {
                return;
            }
            const rows = container.querySelectorAll('[data-order-item]');
            if (rows.length <= 1) {
                const select = rows[0]?.querySelector('select');
                if (select) {
                    select.value = '';
                }
                return;
            }
            remove.closest('[data-order-item]')?.remove();
        });
    }

    /* ---------------- Cart quantity auto-submit ---------------- */

    function initCartForms() {
        document.querySelectorAll('[data-cart-qty-form]').forEach(function (form) {
            const input = form.querySelector('[data-cart-qty]');
            if (!input) {
                return;
            }

            const max = function () {
                const value = parseInt(input.getAttribute('max'), 10);
                return Number.isFinite(value) && value > 0 ? value : 99;
            };

            const clamp = function (value) {
                if (!Number.isFinite(value) || value < 1) {
                    return 1;
                }
                return Math.min(value, max());
            };

            form.querySelector('[data-cart-minus]')?.addEventListener('click', function () {
                const value = (parseInt(input.value, 10) || 1) - 1;
                if (value <= 0) {
                    form.submit();
                    return;
                }
                input.value = String(value);
                form.submit();
            });

            form.querySelector('[data-cart-plus]')?.addEventListener('click', function () {
                input.value = String(clamp((parseInt(input.value, 10) || 0) + 1));
                form.submit();
            });

            input.addEventListener('change', function () {
                input.value = String(clamp(parseInt(input.value, 10) || 1));
                form.submit();
            });
        });
    }
})();