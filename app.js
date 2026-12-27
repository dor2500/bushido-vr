import { WEAPON_CATEGORIES, WEAPONS, TARGET_GROUPS } from './data.js';

const navToggle = document.getElementById('menu-toggle');
const navLinks = document.getElementById('nav-links');

if (navToggle && navLinks) {
  navToggle.addEventListener('click', () => {
    const open = navLinks.classList.toggle('open');
    navToggle.setAttribute('aria-expanded', String(open));
  });
  navLinks.querySelectorAll('a').forEach((link) => {
    link.addEventListener('click', () => {
      navLinks.classList.remove('open');
      navToggle.setAttribute('aria-expanded', 'false');
    });
  });
}

// Weapon Armory filter + rendering (matches Armory.cs stat scaling)
const filtersEl = document.getElementById('weapon-filters');
const weaponsGrid = document.getElementById('weapons-grid');
let activeCat = 'all';

function clampPct(v) {
  return Math.round(Math.max(4, Math.min(100, v * 100)));
}

function statBar(label, ratio) {
  const pct = clampPct(ratio);
  return `
    <div class="stat-row">
      <span>${label}</span>
      <div class="stat-track"><div class="stat-fill" style="width:${pct}%"></div></div>
    </div>
  `;
}

function renderWeapons() {
  const list = activeCat === 'all' ? WEAPONS : WEAPONS.filter((w) => w.cls === activeCat);
  weaponsGrid.innerHTML = list
    .map((w) => {
      const lenRatio = w.length / 1.2;
      const lightRatio = 1 - (w.mass - 0.2) / 2.2;
      return `
        <article class="weapon-card" style="--accent:${w.accent}">
          <div class="weapon-head">
            <h4>${w.name}</h4>
            <span class="weapon-cls">${w.clsHe}</span>
          </div>
          <p class="weapon-desc">${w.desc}</p>
          <div class="stats">
            ${statBar('אורך', lenRatio)}
            ${statBar('קלות', lightRatio)}
            ${statBar('חדות', w.sharp)}
            ${statBar('שליטה', w.control)}
          </div>
        </article>
      `;
    })
    .join('');
}

function renderFilters() {
  filtersEl.innerHTML = WEAPON_CATEGORIES.map((c) => `
    <button class="filter-btn" type="button" data-cat="${c.id}" aria-pressed="${c.id === activeCat}">${c.label}</button>
  `).join('');

  filtersEl.querySelectorAll('.filter-btn').forEach((btn) => {
    btn.addEventListener('click', () => {
      activeCat = btn.dataset.cat;
      filtersEl.querySelectorAll('.filter-btn').forEach((b) => {
        b.setAttribute('aria-pressed', String(b === btn));
      });
      renderWeapons();
    });
  });
}

if (filtersEl && weaponsGrid) {
  renderFilters();
  renderWeapons();
}

// 45 Cuttable Targets
const targetsGrid = document.getElementById('targets-grid');
if (targetsGrid) {
  targetsGrid.innerHTML = TARGET_GROUPS.map((t) => `
    <article class="target-card">
      <div class="target-head">
        <h3>${t.name}</h3>
        <span class="target-count">${t.count} סוגים</span>
      </div>
      <span class="target-matter">חומר: ${t.matter}</span>
      <p>${t.detail}</p>
    </article>
  `).join('');
}
