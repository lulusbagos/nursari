// SB Admin 2 Global DataTable Pagination Helper
(function () {
    function paginateTable(table, resetPage) {
        const tbody = table.querySelector('tbody');
        if (!tbody) return;

        const state = table._sbPaginateState || { page: 1, pageSize: 10 };
        if (resetPage) state.page = 1;
        table._sbPaginateState = state;

        // Collect eligible rows (skip empty-state colspan rows or rows hidden by custom filter)
        const allRows = Array.from(tbody.querySelectorAll('tr'));
        const visibleByFilter = allRows.filter(tr => tr.dataset.sbFilterHidden !== '1');

        const total = visibleByFilter.length;
        const pageSize = state.pageSize;
        const totalPages = Math.max(1, Math.ceil(total / pageSize));
        if (state.page > totalPages) state.page = totalPages;

        const startIdx = (state.page - 1) * pageSize;
        const endIdx = startIdx + pageSize;

        allRows.forEach(tr => {
            if (tr.dataset.sbFilterHidden === '1') {
                tr.style.display = 'none';
            }
        });

        visibleByFilter.forEach((tr, idx) => {
            tr.style.display = (idx >= startIdx && idx < endIdx) ? '' : 'none';
        });

        // Update footer controls
        const footer = table._sbFooter;
        if (!footer) return;

        const infoEl = footer.querySelector('.sb-pg-info');
        const btnsEl = footer.querySelector('.sb-pg-btns');
        const fromN = total === 0 ? 0 : startIdx + 1;
        const toN = Math.min(endIdx, total);
        if (infoEl) {
            infoEl.textContent = `Menampilkan ${fromN} - ${toN} dari ${total} data`;
        }

        if (btnsEl) {
            btnsEl.innerHTML = '';
            const makeBtn = (label, targetPage, active, disabled) => {
                const b = document.createElement('button');
                b.type = 'button';
                b.className = active ? 'btn btn-primary' : 'btn btn-outline';
                b.style.padding = '4px 10px';
                b.style.fontSize = '12px';
                b.textContent = label;
                if (disabled) {
                    b.disabled = true;
                    b.style.opacity = '0.45';
                    b.style.cursor = 'not-allowed';
                } else {
                    b.onclick = () => {
                        state.page = targetPage;
                        paginateTable(table, false);
                    };
                }
                btnsEl.appendChild(b);
            };

            makeBtn('Prev', state.page - 1, false, state.page <= 1);
            for (let p = 1; p <= totalPages; p++) {
                if (totalPages > 7 && Math.abs(p - state.page) > 2 && p !== 1 && p !== totalPages) continue;
                makeBtn(String(p), p, p === state.page, false);
            }
            makeBtn('Next', state.page + 1, false, state.page >= totalPages);
        }
    }

    function initTablePagination(table) {
        if (table._sbInitialized) return;
        // Skip tables that already manage their own pagination
        if (table.id === 'inventory-datatable' || table.id === 'plot-datatable' || table.dataset.noPaginate === 'true') {
            return;
        }
        // Skip tiny 3-row summary tables inside cards unless explicitly marked
        const tbody = table.querySelector('tbody');
        if (!tbody) return;
        const rowCount = tbody.querySelectorAll('tr').length;
        if (rowCount === 0) return;

        // Skip small summary tables inside dashboard-card / stage tabs (<= 4 rows and inside .p-3 small card)
        if (table.closest('#stage-semai, #stage-sapih, #stage-hutan')) return;

        table._sbInitialized = true;
        table._sbPaginateState = { page: 1, pageSize: 10 };

        const footer = document.createElement('div');
        footer.className = 'd-flex justify-content-between align-items-center flex-wrap gap-2 mt-3 pt-2';
        footer.style.borderTop = '1px solid var(--border-color)';
        footer.style.fontSize = '12.5px';
        footer.style.color = 'var(--text-light)';

        footer.innerHTML = `
            <div class="d-flex align-items-center gap-2">
                <span>Tampilkan</span>
                <select class="sb-pg-size" style="width:auto !important;min-width:72px;padding:4px 8px;border:1px solid var(--border-color);border-radius:6px;background:var(--card-bg);color:var(--text-main);font-size:12px;">
                    <option value="10" selected>10</option>
                    <option value="25">25</option>
                    <option value="50">50</option>
                    <option value="99999">Semua</option>
                </select>
                <span class="sb-pg-info"></span>
            </div>
            <div class="d-flex gap-1 sb-pg-btns"></div>
        `;

        const wrapper = table.closest('.table-wrapper') || table.parentElement;
        wrapper.insertAdjacentElement('afterend', footer);
        table._sbFooter = footer;

        footer.querySelector('.sb-pg-size').addEventListener('change', function () {
            table._sbPaginateState.pageSize = parseInt(this.value, 10) || 10;
            paginateTable(table, true);
        });

        paginateTable(table, true);
    }

    window.refreshSbPagination = function (tableOrSelector, resetPage) {
        const tbl = typeof tableOrSelector === 'string' ? document.querySelector(tableOrSelector) : tableOrSelector;
        if (tbl && tbl._sbInitialized) {
            paginateTable(tbl, !!resetPage);
        }
    };

    document.addEventListener('DOMContentLoaded', function () {
        document.querySelectorAll('table.data-table, table.custom-table').forEach(initTablePagination);
    });
})();
