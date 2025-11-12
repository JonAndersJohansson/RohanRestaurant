// Gör funktionerna globala (för onclick="")
window.openForm = function () {
    const box = document.getElementById("myForm");
    if (box) box.style.display = "block";
};

window.closeForm = function () {
    // 1) Avbryt ev. pågående chatt-request
    if (window.chatAbortController) {
        try { window.chatAbortController.abort(); } catch (_) { }
        window.chatAbortController = null;
    }

    // 2) Rensa UI
    const chat = document.getElementById('chat');
    if (chat) chat.replaceChildren(); // rensa alla meddelanden

    const input = document.getElementById('messageInput');
    if (input) input.value = '';

    const form = document.getElementById('chatForm');
    if (form) form.reset(); // nollställ ev. annan state

    // 3) Göm rutan
    const box = document.getElementById("myForm");
    if (box) box.style.display = "none";
};

(function () {
    const form = document.getElementById('chatForm');
    const input = document.getElementById('messageInput');
    const chat = document.getElementById('chat');
    const spinner = document.getElementById('chatSpinner');
    const sendBtn = form.querySelector('.btn-send');

    function append(role, text) {
        const wrap = document.createElement('div');
        wrap.className = role === 'user' ? 'alert alert-primary' : 'alert alert-secondary';
        wrap.style.whiteSpace = 'pre-wrap';
        wrap.textContent = (role === 'user' ? 'Du: ' : 'Éomer: ') + text;
        chat.appendChild(wrap);
        chat.scrollTop = chat.scrollHeight;
    }

    function setLoading(on) {
        // Visa/dölj snurra + lås inputs medan vi väntar
        if (spinner) spinner.classList.toggle('d-none', !on);
        if (chat) chat.setAttribute('aria-busy', on ? 'true' : 'false');
        if (input) input.disabled = on;
        if (sendBtn) sendBtn.disabled = on;
    }

    form.addEventListener('submit', async (e) => {
        e.preventDefault();
        const msg = input.value.trim();
        if (!msg) return;

        append('user', msg);

        const formData = new FormData(form);
        formData.set('message', msg);
        input.value = '';

        const ctrl = new AbortController();
        window.chatAbortController = ctrl;

        try {
            setLoading(true);
            const res = await fetch(form.action, { method: 'POST', body: formData, signal: ctrl.signal });
            if (!res.ok) throw new Error('Serverfel: ' + res.status);
            const data = await res.json();
            append('assistant', data.answer ?? '(tomt svar)');
        } catch (err) {
            if (err.name !== 'AbortError') {
                append('assistant', 'Kunde inte hämta svar.');
                console.error(err);
            }
        } finally {
            setLoading(false);
            if (window.chatAbortController === ctrl) window.chatAbortController = null;
        }
    });

    // Om du stänger chatten mitt i ett anrop: se till att snurran försvinner också
    window.closeForm = function () {
        if (window.chatAbortController) {
            try { window.chatAbortController.abort(); } catch (_) { }
            window.chatAbortController = null;
        }
        setLoading(false);
        if (chat) chat.replaceChildren();
        if (input) input.value = '';
        if (form) form.reset();
        const box = document.getElementById("myForm");
        if (box) box.style.display = "none";
    };
})();

//// --- din IIFE: lägg in AbortController och lite småskydd ---
//(function () {
//    const form = document.getElementById('chatForm');
//    const input = document.getElementById('messageInput');
//    const chat = document.getElementById('chat');

//    function append(role, text) {
//        const wrap = document.createElement('div');
//        wrap.className = role === 'user' ? 'alert alert-primary' : 'alert alert-secondary';
//        wrap.style.whiteSpace = 'pre-wrap';
//        wrap.textContent = (role === 'user' ? 'Du: ' : 'Éomer: ') + text;
//        chat.appendChild(wrap);
//        chat.scrollTop = chat.scrollHeight;
//    }

//    form.addEventListener('submit', async (e) => {
//        e.preventDefault();
//        const msg = input.value.trim();
//        if (!msg) return;

//        append('user', msg);

//        const formData = new FormData(form);
//        formData.set('message', msg);
//        input.value = '';

//        // AbortController så closeForm kan avbryta om user stänger chatten
//        const ctrl = new AbortController();
//        window.chatAbortController = ctrl;

//        try {
//            const res = await fetch(form.action, { method: 'POST', body: formData, signal: ctrl.signal });
//            if (!res.ok) throw new Error('Serverfel: ' + res.status);
//            const data = await res.json();
//            append('assistant', data.answer ?? '(tomt svar)');
//        } catch (err) {
//            if (err.name !== 'AbortError') {
//                append('assistant', 'Kunde inte hämta svar.');
//                console.error(err);
//            }
//        } finally {
//            // städa bort controller-referensen om det är vår aktiva
//            if (window.chatAbortController === ctrl) window.chatAbortController = null;
//        }
//    });
//})();
