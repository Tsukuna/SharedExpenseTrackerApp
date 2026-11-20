(function () {
    'use strict';

    // Only start if SignalR library is loaded
    if (typeof signalR === 'undefined') return;

    let isConnected = false;
    let pendingGroup = null;

    const connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/expense')
        .withAutomaticReconnect()
        .configureLogging(signalR.LogLevel.Warning)
        .build();

    // ── Function to join a list's SignalR group ────────────────────────────────
    window.joinSignalRListGroup = async function (groupId, listId) {
        if (!groupId || !listId) return;
        pendingGroup = { groupId, listId };
        if (isConnected) {
            try {
                await connection.invoke('JoinListGroup', Number(groupId), Number(listId));
            } catch (err) {
                console.warn('[SignalR] Failed to join list group:', err);
            }
        }
    };

    // ── Event: server broadcasts updated remaining share count ─────────────────
    connection.on('RemainingCountChanged', function (groupId, listId, remainingCount, remainingAmount) {
        updateRemainingBadges(remainingCount, remainingAmount);
    });

    // ── Event: server broadcasts when a share record has been settled ───────────
    connection.on('ShareSettled', function (data) {
        if (!data) return;

        // 1. Update remaining count badges
        if (typeof data.remainingCount !== 'undefined') {
            updateRemainingBadges(data.remainingCount, data.remainingAmount);
        }

        // 2. Update the specific share record row
        const row = document.getElementById('record-' + data.shareRecordId);
        if (row) {
            // Update status badge from "Remaining" to "Settled"
            const badgeEl = row.querySelector('.status-badge') || row.querySelector('.rounded-full');
            if (badgeEl) {
                badgeEl.textContent = 'Settled';
                badgeEl.className = 'status-badge rounded-full bg-emerald-100 px-2.5 py-0.5 text-xs font-semibold text-emerald-700';
            }

            // Remove "Confirm Settled" action button if present
            const settleBtn = row.querySelector('.settle-btn');
            if (settleBtn) {
                settleBtn.remove();
            }

            // Add or update the settled date under user's name
            const userMeta = row.querySelector('.record-user-meta') || (row.firstElementChild && row.firstElementChild.children[1]);
            if (userMeta) {
                let dateEl = userMeta.querySelector('.settled-date');
                if (!dateEl) {
                    dateEl = document.createElement('p');
                    dateEl.className = 'settled-date text-xs text-slate-400';
                    userMeta.appendChild(dateEl);
                }
                const dateText = data.settledAtFormatted || 'Just now';
                dateEl.textContent = 'Settled ' + dateText;
            }

            // Real-time visual highlight animation
            row.classList.add('bg-emerald-50/70', 'transition-colors', 'duration-500');
            setTimeout(() => {
                row.classList.remove('bg-emerald-50/70');
            }, 3000);
        }

        // 3. Update expense card if all shares are now settled
        if (data.expenseId) {
            const expCard = document.getElementById('expense-' + data.expenseId);
            if (expCard && data.isExpenseAllSettled) {
                expCard.classList.add('opacity-70');
                const titleGroup = expCard.querySelector('.expense-title-group') || expCard.querySelector('.flex.items-center.gap-2');
                if (titleGroup && !titleGroup.querySelector('.all-settled-badge')) {
                    const allBadge = document.createElement('span');
                    allBadge.className = 'all-settled-badge rounded-full bg-emerald-100 px-2 py-0.5 text-xs font-semibold text-emerald-700';
                    allBadge.textContent = 'All Settled';
                    titleGroup.appendChild(allBadge);
                }
            }
        }

        // 4. Notify other users with real-time toast
        const currentUserId = (window._signalRConfig && window._signalRConfig.currentUserId) ||
            (typeof CURRENT_USER_ID !== 'undefined' ? CURRENT_USER_ID : 0);

        if (currentUserId && typeof showToast === 'function') {
            // Only show toast if this user wasn't the one who triggered the settle button
            if (Number(data.settledByUserId) !== Number(currentUserId)) {
                if (Number(data.userId) === Number(currentUserId)) {
                    showToast('Your share was confirmed settled!', 'success');
                } else {
                    const name = data.userFullName || 'A member';
                    showToast(`${name}'s share was confirmed settled.`, 'info');
                }
            }
        }

        // Dispatch custom event for real-time reactive page updates (e.g. Summary view)
        window.dispatchEvent(new CustomEvent('expense:settled', { detail: data }));
    });

    // ── Update Remaining Badges Helper ──────────────────────────────────────────
    function updateRemainingBadges(remainingCount, remainingAmount) {
        // List detail page badges
        const countEl = document.getElementById('remaining-count');
        const badgeEl = document.getElementById('remaining-badge');
        if (countEl) countEl.textContent = remainingCount;
        if (badgeEl) {
            if (typeof remainingAmount !== 'undefined') {
                badgeEl.innerHTML = `<span id="remaining-count">${remainingCount}</span> remaining &bull; ${formatAmount(remainingAmount)} MMK`;
            } else {
                badgeEl.innerHTML = `<span id="remaining-count">${remainingCount}</span> remaining`;
            }
        }

        // Global navigation badge
        const globalCount = document.getElementById('global-remaining-count') || document.getElementById('global-unpaid-count');
        const globalBadge = document.getElementById('global-remaining-badge') || document.getElementById('global-unpaid-badge');
        if (globalCount) globalCount.textContent = remainingCount;
        if (globalBadge) {
            if (remainingCount > 0) {
                globalBadge.classList.remove('hidden');
                globalBadge.classList.add('inline-flex');
            } else {
                globalBadge.classList.add('hidden');
                globalBadge.classList.remove('inline-flex');
            }
        }
    }

    // ── Start connection ────────────────────────────────────────────────────────
    async function startConnection() {
        try {
            await connection.start();
            isConnected = true;

            // Join the scoped SignalR group for the current list (if on list details page)
            const cfg = window._signalRConfig || pendingGroup;
            if (cfg && cfg.groupId && cfg.listId) {
                await connection.invoke('JoinListGroup', Number(cfg.groupId), Number(cfg.listId));
            }
        } catch (err) {
            console.warn('[SignalR] Connection failed, will retry:', err);
        }
    }

    startConnection();

    // ── Reconnected: re-join the group ─────────────────────────────────────────
    connection.onreconnected(async () => {
        isConnected = true;
        const cfg = window._signalRConfig || pendingGroup;
        if (cfg && cfg.groupId && cfg.listId) {
            try {
                await connection.invoke('JoinListGroup', Number(cfg.groupId), Number(cfg.listId));
            } catch (e) { /* ignore */ }
        }
    });

    connection.onclose(() => {
        isConnected = false;
    });

    // ── Helpers ────────────────────────────────────────────────────────────────
    function formatAmount(val) {
        return Number(val || 0).toLocaleString();
    }
})();
