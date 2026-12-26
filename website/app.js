(() => {
  'use strict';

  // 托管在 Cloudflare 时，短横线域名统一跳到正式域名（真正的 301 由 Cloudflare Worker 负责）。
  if (location.hostname.toLowerCase().startsWith('liquid-widget.')) {
    const target = 'https://liquidwidget.' + location.hostname.slice('liquid-widget.'.length);
    location.replace(target + location.pathname + location.search + location.hash);
    return;
  }

  document.documentElement.classList.add('js');

  const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
  const glass = window.QyinGlass;

  /* ── 背景：中性石墨底色 + 两团很慢的柔光，同时作为玻璃按钮的折射源 ── */

  const bg = document.getElementById('bg');
  const ctx = bg.getContext('2d', { alpha: false });
  const lights = [
    { x: 0.80, y: 0.08, r: 0.82, c: [232, 225, 210], a: 0.075, sx: 0.00010, sy: 0.00007, p: 0.0 },
    { x: 0.10, y: 0.82, r: 0.78, c: [152, 166, 182], a: 0.075, sx: 0.00008, sy: 0.00011, p: 2.1 },
    { x: 0.54, y: 0.48, r: 0.58, c: [255, 255, 255], a: 0.02, sx: 0.00006, sy: 0.00008, p: 4.2 },
  ];

  let W = 0;
  let H = 0;

  function resize() {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    W = window.innerWidth;
    H = window.innerHeight;
    bg.width = Math.round(W * dpr);
    bg.height = Math.round(H * dpr);
    bg.style.width = W + 'px';
    bg.style.height = H + 'px';
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  }

  function paintBackground(time) {
    const t = time || 0;
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    ctx.scale(bg.width / W, bg.height / H);

    const base = ctx.createLinearGradient(0, 0, W * 0.25, H);
    base.addColorStop(0, '#0c0c0e');
    base.addColorStop(0.48, '#111113');
    base.addColorStop(1, '#09090a');
    ctx.fillStyle = base;
    ctx.fillRect(0, 0, W, H);

    const span = Math.max(W, H);
    for (const light of lights) {
      const cx = W * (light.x + Math.sin(t * light.sx + light.p) * 0.045);
      const cy = H * (light.y + Math.cos(t * light.sy + light.p) * 0.04);
      const radius = span * light.r;
      const gradient = ctx.createRadialGradient(cx, cy, 0, cx, cy, radius);
      const [r, g, b] = light.c;
      gradient.addColorStop(0, `rgba(${r}, ${g}, ${b}, ${light.a})`);
      gradient.addColorStop(0.55, `rgba(${r}, ${g}, ${b}, ${light.a * 0.34})`);
      gradient.addColorStop(1, `rgba(${r}, ${g}, ${b}, 0)`);
      ctx.fillStyle = gradient;
      ctx.fillRect(0, 0, W, H);
    }

    const veil = ctx.createLinearGradient(0, H * 0.5, 0, H);
    veil.addColorStop(0, 'rgba(8, 8, 9, 0)');
    veil.addColorStop(1, 'rgba(8, 8, 9, 0.55)');
    ctx.fillStyle = veil;
    ctx.fillRect(0, 0, W, H);
  }

  function backdrop(context) {
    context.drawImage(bg, 0, 0, bg.width, bg.height, 0, 0, W, H);
  }

  let lastPaint = 0;
  let lastRefresh = 0;
  function loop(now) {
    if (!reduceMotion.matches) {
      if (now - lastPaint > 40) {
        paintBackground(now);
        lastPaint = now;
        if (glass && glass.refresh && now - lastRefresh > 180) {
          lastRefresh = now;
          glass.refresh();
        }
      }
      requestAnimationFrame(loop);
    }
  }

  resize();
  paintBackground(0);
  window.addEventListener('resize', () => {
    resize();
    paintBackground(performance.now());
    if (glass && glass.refresh) glass.refresh();
  });
  if (!reduceMotion.matches) requestAnimationFrame(loop);

  /* ── 玻璃按钮：Qyin Liquid Glass 只挂在三个主 CTA 上 ── */

  const baseOptions = { theme: 'dark', quality: 'auto', backdrop, reflection: 'soft', appearance: 'persistent' };
  if (glass) {
    for (const el of document.querySelectorAll('.qg-btn')) {
      try { glass.button(el, baseOptions); } catch (err) { console.warn('Qyin glass:', err.message); }
    }
  }

  /* ── 演示数据：时钟与指标 ── */

  const clock = document.getElementById('mockClock');
  const deskClock = document.getElementById('deskClock');
  const date = document.getElementById('mockDate');
  const weekdays = ['星期日', '星期一', '星期二', '星期三', '星期四', '星期五', '星期六'];

  function tickClock() {
    const now = new Date();
    const hh = String(now.getHours()).padStart(2, '0');
    const mm = String(now.getMinutes()).padStart(2, '0');
    if (clock) clock.textContent = hh + ':' + mm;
    if (deskClock) deskClock.textContent = hh + ':' + mm;
    if (date) date.textContent = `${weekdays[now.getDay()]} · ${now.getMonth() + 1}月${now.getDate()}日`;
  }
  tickClock();
  setInterval(tickClock, 15000);

  const cpuVal = document.getElementById('cpuVal');
  const memVal = document.getElementById('memVal');
  const cpuBar = document.getElementById('cpuBar');
  const memBar = document.getElementById('memBar');
  let cpu = 24;
  let mem = 61;

  if (!reduceMotion.matches) {
    setInterval(() => {
      cpu = Math.max(6, Math.min(78, cpu + (Math.random() * 14 - 7)));
      mem = Math.max(35, Math.min(88, mem + (Math.random() * 4 - 2)));
      if (cpuVal) cpuVal.textContent = Math.round(cpu) + '%';
      if (memVal) memVal.textContent = Math.round(mem) + '%';
      if (cpuBar) cpuBar.style.width = cpu.toFixed(0) + '%';
      if (memBar) memBar.style.width = mem.toFixed(0) + '%';
    }, 1800);
  }

  /* ── 桌面模型：拖动卡片，双击复位 ── */

  const desk = document.getElementById('desk');
  if (desk) {
    const cards = Array.from(desk.querySelectorAll('[data-drag]'));
    const clamp = (v, lo, hi) => Math.min(Math.max(v, lo), Math.max(lo, hi));

    for (const card of cards) {
      let drag = null;

      card.addEventListener('pointerdown', (e) => {
        if (e.pointerType === 'mouse' && e.button !== 0) return;
        const deskRect = desk.getBoundingClientRect();
        const rect = card.getBoundingClientRect();
        card.style.left = (rect.left - deskRect.left) + 'px';
        card.style.top = (rect.top - deskRect.top) + 'px';
        card.style.width = card.offsetWidth + 'px';
        card.classList.add('is-dragging');
        drag = { id: e.pointerId, dx: e.clientX - rect.left, dy: e.clientY - rect.top };
        try { card.setPointerCapture(e.pointerId); } catch { /* 忽略 */ }
        e.preventDefault();
      });

      card.addEventListener('pointermove', (e) => {
        if (!drag || e.pointerId !== drag.id) return;
        const r = desk.getBoundingClientRect();
        const maxX = r.width - card.offsetWidth;
        const maxY = r.height - card.offsetHeight - 58;
        card.style.left = clamp(e.clientX - r.left - drag.dx, 0, maxX) + 'px';
        card.style.top = clamp(e.clientY - r.top - drag.dy, 30, maxY) + 'px';
      });

      const endDrag = (e) => {
        if (!drag || e.pointerId !== drag.id) return;
        drag = null;
        card.classList.remove('is-dragging');
        try { card.releasePointerCapture(e.pointerId); } catch { /* 忽略 */ }
      };
      card.addEventListener('pointerup', endDrag);
      card.addEventListener('pointercancel', endDrag);

      const resetCard = () => {
        card.style.left = '';
        card.style.top = '';
        card.style.width = '';
      };
      card.addEventListener('dblclick', resetCard);
    }

    let resizeTimer = 0;
    window.addEventListener('resize', () => {
      clearTimeout(resizeTimer);
      resizeTimer = window.setTimeout(() => {
        for (const card of cards) {
          card.style.left = '';
          card.style.top = '';
          card.style.width = '';
        }
      }, 140);
    });
  }

  /* ── 滚动出现：只加一点位移，不依赖动画也能读到全部内容 ── */

  const reveals = Array.from(document.querySelectorAll('.reveal'));
  if ('IntersectionObserver' in window && !reduceMotion.matches) {
    const observer = new IntersectionObserver((entries) => {
      for (const entry of entries) {
        if (!entry.isIntersecting) continue;
        entry.target.classList.add('is-in');
        observer.unobserve(entry.target);
      }
    }, { rootMargin: '0px 0px -8% 0px', threshold: 0.06 });
    for (const el of reveals) observer.observe(el);
  } else {
    for (const el of reveals) el.classList.add('is-in');
  }

  /* ── 下载：所有入口统一指向 GitHub Releases 页面，这里只同步最新稳定版版本号 ── */

  const repo = 'JudeKwong/LiquidWidget';
  fetch(`https://api.github.com/repos/${repo}/releases/latest`, {
    headers: { Accept: 'application/vnd.github+json' },
  })
    .then((res) => (res.ok ? res.json() : null))
    .then((release) => {
      if (!release) return;
      const version = String(release.tag_name || '').replace(/^v/i, '');
      if (!version) return;
      for (const node of document.querySelectorAll('[data-version]')) node.textContent = version;
    })
    .catch(() => { /* 离线时保留 HTML 里的兜底版本号 */ });
})();
