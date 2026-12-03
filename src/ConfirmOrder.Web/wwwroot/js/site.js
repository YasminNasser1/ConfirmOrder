function toggleSidebar() {
    const sb = document.getElementById('appSidebar');
    const bd = document.getElementById('sidebarBackdrop');
    if (sb && bd) {
        sb.classList.toggle('show');
        bd.classList.toggle('d-none');
    }
}

function filterTableRows(inputId, tableId) {
    const query = (document.getElementById(inputId)?.value || '').toLowerCase();
    const rows = document.querySelectorAll(`#${tableId} tbody tr`);
    rows.forEach(row => {
        row.style.display = row.innerText.toLowerCase().includes(query) ? '' : 'none';
    });
}

function copyText(elementId, btn) {
    const el = document.getElementById(elementId);
    if (!el) return;
    el.select();
    navigator.clipboard.writeText(el.value);
    if (btn) {
        const originalHtml = btn.innerHTML;
        btn.innerHTML = '<i class="bi bi-check2 text-success"></i> تم النسخ';
        setTimeout(() => { btn.innerHTML = originalHtml; }, 1800);
    }
}
