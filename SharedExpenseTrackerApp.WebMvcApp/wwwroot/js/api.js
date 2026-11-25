
// ── HTTP helper using jQuery AJAX ────────────────────────────────────────────
function _ajax(method, url, data) {
    const headers = { 'X-Requested-With': 'XMLHttpRequest' };
    const token = $('input[name="__RequestVerificationToken"]').val();
    if (token) headers['RequestVerificationToken'] = token;

    return new Promise((resolve, reject) => {
        $.ajax({
            url: url,
            method: method,
            headers: headers,
            contentType: data ? 'application/json; charset=utf-8' : undefined,
            data: data ? JSON.stringify(data) : undefined,
            dataType: 'json'
        }).done(responseData => {
            resolve({ data: responseData });
        }).fail(jqXHR => {
            const err = new Error(jqXHR.statusText || 'Request failed');
            err.response = {
                status: jqXHR.status,
                data: jqXHR.responseJSON || { message: jqXHR.statusText }
            };
            reject(err);
        });
    });
}

const _http = {
    get: (url) => _ajax('GET', url),
    post: (url, data) => _ajax('POST', url, data)
};

// ── Public API object ─────────────────────────────────────────────────────────
const api = {

    // ── Lists ─────────────────────────────────────────────────────────────────
    getGroupLists(groupId) {
        return _http.get(`/Lists/GroupLists?groupId=${groupId}`);
    },

    createList(groupId, name) {
        return _http.post('/Lists/Create', { groupId, name });
    },

    editList(listId, name) {
        return _http.post('/Lists/Edit', { listId, name });
    },

    deleteList(listId, groupId) {
        return _http.post('/Lists/Delete', { listId, groupId });
    },

    // ── Expenses (Shared Expense with Split Logic) ────────────────────────────

    /**
     * Create a shared expense.
     */
    createExpense(listId, groupId, name, description, amount, paidByUserId, shareAmongUserIds = null, excludePayerFromShare = false, treatedAmount = null, category = null) {
        return _http.post('/Expenses/Create', {
            listId,
            groupId,
            name,
            description,
            category,
            amount,
            paidByUserId,
            shareAmongUserIds,
            excludePayerFromShare,
            treatedAmount
        });
    },

    /**
     * Update a shared expense.
     */
    updateExpense(expenseId, listId, groupId, name, description, amount, paidByUserId, shareAmongUserIds = null, excludePayerFromShare = false, treatedAmount = null, category = null) {
        return _http.post(`/Expenses/Edit/${expenseId}`, {
            listId,
            groupId,
            name,
            description,
            category,
            amount,
            paidByUserId,
            shareAmongUserIds,
            excludePayerFromShare,
            treatedAmount
        });
    },

    /**
     * Delete a shared expense.
     */
    deleteExpense(expenseId, listId, groupId) {
        return _http.post(`/Expenses/Delete/${expenseId}`, { listId, groupId });
    },

    /**
     * Confirm that a member has settled their share in cash.
     */
    settleShare(shareRecordId, listId, groupId) {
        return _http.post('/Expenses/Settle', { shareRecordId, listId, groupId });
    },

    /**
     * Get paginated and filtered expenses for a list.
     */
    getPagedExpenses(listId, { status = 'all', search = '', pageNumber = 1, pageSize = 10 } = {}) {
        const params = new URLSearchParams({
            listId,
            status,
            search: search || '',
            pageNumber,
            pageSize
        });
        return _http.get(`/Expenses/GetPagedList?${params.toString()}`);
    },

    /**
     * Get group members (for "Paid By" and "Share Among" selectors).
     */
    getGroupMembers(groupId) {
        return _http.get(`/Groups/Members?groupId=${groupId}`);
    }
};

// ── Global toast helper ───────────────────────────────────────────────────────
/**
 * Show a toast notification.
 * @param {string} message
 * @param {'success'|'error'|'info'} type
 */
function showToast(message, type = 'info') {
    const container = document.getElementById('toast-container');
    if (!container) return;

    const colours = {
        success: 'bg-emerald-600',
        error: 'bg-rose-600',
        info: 'bg-brand-600'
    };

    const icons = {
        success: '<path stroke-linecap="round" stroke-linejoin="round" d="M9 12l2 2 4-4m6 2a9 9 0 11-18 0 9 9 0 0118 0z" />',
        error: '<path stroke-linecap="round" stroke-linejoin="round" d="M12 8v4m0 4h.01M21 12a9 9 0 11-18 0 9 9 0 0118 0z" />',
        info: '<path stroke-linecap="round" stroke-linejoin="round" d="M13 16h-1v-4h-1m1-4h.01M21 12a9 9 0 11-18 0 9 9 0 0118 0z" />'
    };

    const toast = document.createElement('div');
    toast.className = `pointer-events-auto flex items-center justify-between gap-3 rounded-2xl ${colours[type] || colours.info} px-4 py-3 text-sm font-semibold text-white shadow-xl shadow-slate-900/10
                       translate-x-4 opacity-0 transition-all duration-300 transform`;
    toast.innerHTML = `
        <div class="flex items-center gap-2.5">
            <svg xmlns="http://www.w3.org/2000/svg" class="h-5 w-5 flex-shrink-0" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                ${icons[type] || icons.info}
            </svg>
            <span>${message}</span>
        </div>
        <button type="button" class="ml-2 text-white/80 hover:text-white transition-colors focus:outline-none cursor-pointer" aria-label="Close">
            <svg xmlns="http://www.w3.org/2000/svg" class="h-4 w-4" fill="none" viewBox="0 0 24 24" stroke="currentColor" stroke-width="2">
                <path stroke-linecap="round" stroke-linejoin="round" d="M6 18L18 6M6 6l12 12" />
            </svg>
        </button>`;

    container.appendChild(toast);

    requestAnimationFrame(() => {
        toast.classList.remove('translate-x-4', 'opacity-0');
        toast.classList.add('translate-x-0', 'opacity-100');
    });

    let isDismissed = false;
    const dismiss = () => {
        if (isDismissed) return;
        isDismissed = true;
        toast.classList.remove('translate-x-0', 'opacity-100');
        toast.classList.add('translate-x-4', 'opacity-0');
        setTimeout(() => {
            if (toast.parentNode) {
                toast.remove();
            }
        }, 320);
    };

    const closeBtn = toast.querySelector('button');
    if (closeBtn) {
        closeBtn.addEventListener('click', dismiss);
    }

    setTimeout(dismiss, 3500);
}
