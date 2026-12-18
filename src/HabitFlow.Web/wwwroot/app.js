// Phần nhỏ cần trình duyệt làm: chế độ sáng/tối + màu nhấn, tải tệp báo cáo, thông báo nhắc nhở, phím tắt.
window.hf = {
    theme(mode, accent) {
        const root = document.documentElement;
        root.dataset.theme = mode || "system";
        root.dataset.accent = accent || "indigo";
        const color = getComputedStyle(root).getPropertyValue("--primary").trim();
        document.querySelector('meta[name="theme-color"]')?.setAttribute("content", color || "#5B5BEB");
    },

    async download(fileName, streamRef) {
        const blob = new Blob([await streamRef.arrayBuffer()]);
        const url = URL.createObjectURL(blob);
        const link = document.createElement("a");
        link.href = url;
        link.download = fileName;
        document.body.appendChild(link);
        link.click();
        link.remove();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    },

    notificationState() {
        return "Notification" in window ? Notification.permission : "unsupported";
    },

    async askNotification() {
        if (!("Notification" in window)) return "unsupported";
        return await Notification.requestPermission();
    },

    notify(title, body, sound) {
        if ("Notification" in window && Notification.permission === "granted" && document.visibilityState !== "visible") {
            try { new Notification(title, { body, icon: "logo.png", tag: body }); } catch { /* Android Chrome cần service worker */ }
        }
        if (sound) hf.beep();
    },

    beep() {
        try {
            const ctx = new (window.AudioContext || window.webkitAudioContext)();
            const osc = ctx.createOscillator();
            const gain = ctx.createGain();
            osc.frequency.value = 880;
            gain.gain.setValueAtTime(0.15, ctx.currentTime);
            gain.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + 0.4);
            osc.connect(gain).connect(ctx.destination);
            osc.start();
            osc.stop(ctx.currentTime + 0.4);
        } catch { /* trình duyệt chặn âm thanh khi chưa có thao tác */ }
    },

    // Ctrl+1…6 chuyển trang, Ctrl+N thói quen mới, Esc đóng hộp thoại.
    shortcuts(dotnet) {
        document.addEventListener("keydown", e => {
            if (e.key === "Escape") { dotnet.invokeMethodAsync("Escape"); return; }
            if (!(e.ctrlKey || e.metaKey) || e.altKey) return;
            if (e.key >= "1" && e.key <= "9") { e.preventDefault(); dotnet.invokeMethodAsync("Shortcut", e.key); }
            else if (e.key.toLowerCase() === "n") { e.preventDefault(); dotnet.invokeMethodAsync("Shortcut", "n"); }
        });
    },

    focus(selector) {
        setTimeout(() => document.querySelector(selector)?.focus(), 30);
    }
};
