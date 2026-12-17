(function () {
  const languageJsonUrl = '/js/language.json';
  const storageKey = 'yekaCleaningLanguage';
  const languageLabels = {
    english: 'English',
    amharic: 'Amharic',
    oromifa: 'Oromifa',
    tigrigna: 'Tigrigna'
  };

  const state = {
    translations: null,
    currentLanguage: 'english'
  };

  function getStoredLanguage() {
    return window.localStorage.getItem(storageKey) || 'english';
  }

  function setStoredLanguage(language) {
    window.localStorage.setItem(storageKey, language);
    state.currentLanguage = language;
  }

  function getLanguageLabel(language) {
    return languageLabels[language] || language;
  }

  async function loadTranslations() {
    if (state.translations) {
      return state.translations;
    }

    try {
      const response = await fetch(languageJsonUrl, { cache: 'no-store' });
      if (!response.ok) {
        throw new Error(`Unable to load translation data: ${response.status}`);
      }
      state.translations = await response.json();
    } catch (error) {
      console.error('Translation load error:', error);
      state.translations = { english: {} };
    }

    return state.translations;
  }

  function getTranslation(language, key) {
    const translations = state.translations || {};
    const languageMap = translations[language] || translations.english || {};
    if (languageMap && key in languageMap) {
      return languageMap[key];
    }
    if (translations.english && key in translations.english) {
      return translations.english[key];
    }
    return null;
  }

  function translateElement(element, language) {
    const key = element.dataset.i18n;
    if (!key) {
      return;
    }

    const translation = getTranslation(language, key);
    if (translation == null) {
      return;
    }

    if (element.dataset.i18nHtml !== undefined) {
      element.innerHTML = translation;
    } else {
      element.textContent = translation;
    }
  }

  function translateAttributes(language) {
    document.querySelectorAll('[data-i18n-placeholder]').forEach(el => {
      const key = el.dataset.i18nPlaceholder;
      const translation = getTranslation(language, key);
      if (translation != null) {
        el.placeholder = translation;
      }
    });

    document.querySelectorAll('[data-i18n-title]').forEach(el => {
      const key = el.dataset.i18nTitle;
      const translation = getTranslation(language, key);
      if (translation != null) {
        if (el.tagName.toLowerCase() === 'title') {
          el.textContent = translation;
        } else {
          el.title = translation;
        }
      }
    });

    document.querySelectorAll('[data-i18n-value]').forEach(el => {
      const key = el.dataset.i18nValue;
      const translation = getTranslation(language, key);
      if (translation != null) {
        el.value = translation;
      }
    });
  }

  function translatePage(language) {
    if (!state.translations) {
      return;
    }

    const effectiveLanguage = language || state.currentLanguage || getStoredLanguage();
    state.currentLanguage = effectiveLanguage;

    document.documentElement.lang = effectiveLanguage === 'english' ? 'en' : effectiveLanguage === 'amharic' ? 'am' : effectiveLanguage === 'oromifa' ? 'om' :effectiveLanguage === 'tigrigna' ? 'tr' :'en';

    document.querySelectorAll('[data-i18n]').forEach(element => translateElement(element, effectiveLanguage));
    translateAttributes(effectiveLanguage);
    updateLanguageSelector(effectiveLanguage);

    if (window.YekaTranslation && typeof window.YekaTranslation.onLanguageChanged === 'function') {
      window.YekaTranslation.onLanguageChanged(effectiveLanguage);
    }
  }

  function updateLanguageSelector(language) {
    const select = document.getElementById('languageSelect');
    if (!select) {
      return;
    }

    if (select.value !== language) {
      select.value = language;
    }
  }

  function populateLanguageSelector() {
    const select = document.getElementById('languageSelect');
    if (!select) {
      return;
    }

    select.innerHTML = '';
    if (!state.translations) {
      return;
    }

    Object.keys(state.translations).forEach(language => {
      const option = document.createElement('option');
      option.value = language;
      option.textContent = getLanguageLabel(language);
      select.appendChild(option);
    });

    const current = getStoredLanguage();
    if (state.translations[current]) {
      select.value = current;
    }

    select.addEventListener('change', event => {
      const selected = event.target.value;
      setStoredLanguage(selected);
      translatePage(selected);
    });
  }

  window.YekaTranslation = {
    get currentLanguage() {
      return state.currentLanguage;
    },
    set currentLanguage(language) {
      setStoredLanguage(language);
      translatePage(language);
    },
    get(key) {
      return getTranslation(state.currentLanguage, key);
    },
    onLanguageChanged: null,
    async init() {
      await loadTranslations();
      const current = getStoredLanguage();
      state.currentLanguage = current;
      populateLanguageSelector();
      translatePage(current);
    }
  };

  document.addEventListener('DOMContentLoaded', () => {
    window.YekaTranslation.init();
  });
})();

// ── Google Translate — Cookie + Reload Method ────────────────────────────────
// The ONLY reliable way to programmatically switch GT language:
// 1. Set the googtrans cookie to /en/<lang>
// 2. Reload the page — GT reads the cookie on load and translates automatically
//
// Languages: EN · AM (Amharic) · OM (Oromiffa) · TI (Tigrigna) · SO (Somali)
// ─────────────────────────────────────────────────────────────────────────────
(function () {
  'use strict';

  var LANGS = [
    { code: 'en', label: 'English',  flag: '🇬🇧' },
    { code: 'am', label: 'አማርኛ',   flag: '🇪🇹' },
    { code: 'om', label: 'Oromiffa', flag: '🇪🇹' },
    { code: 'ti', label: 'ትግርኛ',   flag: '🇪🇹' },
    { code: 'so', label: 'Soomaali', flag: '🇸🇴' }
  ];

  // ── Cookie helpers ────────────────────────────────────────────────────────
  function getCookie(name) {
    var match = document.cookie.match(new RegExp('(?:^|;\\s*)' + name + '=([^;]*)'));
    return match ? decodeURIComponent(match[1]) : null;
  }

  function setCookie(name, value, path, domain) {
    var c = name + '=' + encodeURIComponent(value) + '; path=' + (path || '/');
    if (domain) c += '; domain=' + domain;
    document.cookie = c;
  }

  function deleteCookie(name, path, domain) {
    var exp = '; expires=Thu, 01 Jan 1970 00:00:00 UTC';
    document.cookie = name + '=' + exp + '; path=' + (path || '/');
    if (domain) document.cookie = name + '=' + exp + '; path=' + (path || '/') + '; domain=' + domain;
  }

  // ── Detect current active language from cookie ────────────────────────────
  function activeLang() {
    var ck = getCookie('googtrans');           // e.g. "/en/am"
    if (!ck || ck === '/en/en' || ck === '/auto/en') return 'en';
    var parts = ck.split('/');
    return parts[parts.length - 1] || 'en';
  }

  // ── Switch language: set cookie + reload ─────────────────────────────────
  function switchLang(code) {
    if (code === 'en') {
      // Clear translation cookies on both root and subdomain
      deleteCookie('googtrans', '/');
      deleteCookie('googtrans', '/', location.hostname);
      deleteCookie('googtrans', '/', '.' + location.hostname);
    } else {
      var val = '/en/' + code;
      setCookie('googtrans', val, '/');
      setCookie('googtrans', val, '/', '.' + location.hostname);
    }
    location.reload();
  }

  // ── Banner killer ─────────────────────────────────────────────────────────
  function killBanner() {
    if (document.body) document.body.style.top = '';
    var b = document.querySelector('.goog-te-banner-frame');
    if (b) {
      b.style.display    = 'none';
      b.style.visibility = 'hidden';
      b.style.height     = '0';
    }
    document.querySelectorAll('body > .skiptranslate').forEach(function (e) {
      e.style.display = 'none';
    });
  }

  // ── Inject CSS ────────────────────────────────────────────────────────────
  function injectStyles() {
    if (document.getElementById('yk-gt-css')) return;
    var s = document.createElement('style');
    s.id = 'yk-gt-css';
    s.textContent = [
      /* Hide GT native widget but keep in DOM */
      '#google_translate_element{position:fixed;bottom:-9999px;left:-9999px;opacity:0;pointer-events:none;width:0;height:0;overflow:hidden;}',
      /* Kill GT banner */
      '.goog-te-banner-frame,#goog-gt-tt,.goog-te-balloon-frame{display:none!important;visibility:hidden!important;height:0!important;}',
      'body>.skiptranslate{display:none!important;}',
      'body{top:0!important;}',
      /* ── Custom language button ── */
      '.yk-wrap{position:relative;display:inline-block;}',
      '.yk-btn{display:inline-flex;align-items:center;gap:6px;',
      '  background:rgba(255,255,255,.15);border:1.5px solid rgba(255,255,255,.32);',
      '  border-radius:8px;padding:5px 11px;color:#fff;',
      '  font-size:.82rem;font-weight:600;cursor:pointer;',
      '  white-space:nowrap;user-select:none;transition:background .15s;}',
      '.yk-btn:hover{background:rgba(255,255,255,.28);}',
      '.yk-arrow{font-size:.6rem;opacity:.75;transition:transform .18s;}',
      '.yk-wrap.open .yk-arrow{transform:rotate(180deg);}',
      /* ── Dropdown panel ── */
      '.yk-menu{display:none;position:absolute;top:calc(100% + 7px);right:0;',
      '  background:#fff;border-radius:12px;',
      '  box-shadow:0 10px 40px rgba(0,0,0,.22),0 2px 8px rgba(0,0,0,.1);',
      '  min-width:175px;z-index:99999;overflow:hidden;}',
      '.yk-wrap.open .yk-menu{display:block;animation:ykIn .14s ease;}',
      '@keyframes ykIn{from{opacity:0;transform:translateY(-5px)}to{opacity:1;transform:translateY(0)}}',
      /* ── Menu items ── */
      '.yk-item{display:flex;align-items:center;gap:10px;',
      '  padding:10px 15px;font-size:.875rem;font-weight:500;',
      '  color:#1a1a2e;cursor:pointer;transition:background .1s;}',
      '.yk-item:hover{background:#f0f7ff;color:#1d4ed8;}',
      '.yk-item.yk-active{background:#eff6ff;color:#1d4ed8;font-weight:700;}',
      '.yk-item .yk-chk{margin-left:auto;font-size:.78rem;color:#1d4ed8;}',
      '.yk-flag{font-size:1.05rem;flex-shrink:0;}'
    ].join('');
    document.head.appendChild(s);
  }

  // ── Build custom dropdown inside the wrapper ──────────────────────────────
  function buildDropdown(wrapper) {
    if (wrapper.querySelector('.yk-wrap')) return; // already built

    var current = activeLang();
    var cur = LANGS.find(function (l) { return l.code === current; }) || LANGS[0];

    // Outer container
    var wrap = document.createElement('div');
    wrap.className = 'yk-wrap';

    // Button
    var btn = document.createElement('div');
    btn.className = 'yk-btn';
    btn.innerHTML =
      '<span class="yk-flag">' + cur.flag + '</span>' +
      '<span class="yk-lbl">'  + cur.label + '</span>' +
      '<span class="yk-arrow">&#9660;</span>';

    // Menu
    var menu = document.createElement('div');
    menu.className = 'yk-menu';

    LANGS.forEach(function (lang) {
      var item = document.createElement('div');
      item.className = 'yk-item' + (lang.code === current ? ' yk-active' : '');
      item.innerHTML =
        '<span class="yk-flag">'  + lang.flag  + '</span>' +
        '<span>'                   + lang.label + '</span>' +
        (lang.code === current ? '<span class="yk-chk">&#10003;</span>' : '');

      item.addEventListener('click', function (e) {
        e.stopPropagation();
        wrap.classList.remove('open');
        if (lang.code !== activeLang()) switchLang(lang.code);
      });
      menu.appendChild(item);
    });

    btn.addEventListener('click', function (e) {
      e.stopPropagation();
      initGTWidget();
      // Close any other open dropdowns on page
      document.querySelectorAll('.yk-wrap.open').forEach(function (w) {
        if (w !== wrap) w.classList.remove('open');
      });
      wrap.classList.toggle('open');
    });

    document.addEventListener('click', function () {
      wrap.classList.remove('open');
    });

    wrap.appendChild(btn);
    wrap.appendChild(menu);

    // Replace content of the gt-nav-wrap / translate-wrap with our button
    wrapper.innerHTML = '';
    wrapper.appendChild(wrap);
  }

  // ── Init GT widget (hidden, just for translation engine) ─────────────────
  function initGTWidget() {
    window.googleTranslateElementInit = function () {
      if (document.querySelector('#google_translate_element .goog-te-combo')) return;
      /* global google */
      try {
        new google.translate.TranslateElement(
          { pageLanguage: 'en', includedLanguages: 'en,am,om,ti,so', autoDisplay: false },
          'google_translate_element'
        );
      } catch (e) { /* ignore */ }
      setTimeout(killBanner, 300);
      setTimeout(killBanner, 1000);
      setTimeout(killBanner, 3000);
    };

    if (!document.querySelector('script[src*="translate.google.com"]')) {
      var s = document.createElement('script');
      s.src = 'https://translate.google.com/translate_a/element.js?cb=googleTranslateElementInit';
      s.async = true;
      document.body.appendChild(s);
    } else if (window.google && window.google.translate) {
      window.googleTranslateElementInit();
    }
  }

  // ── Main entry ────────────────────────────────────────────────────────────
  function init() {
    var containers = document.querySelectorAll('#google_translate_element');
    if (!containers.length) return;

    injectStyles();

    // Keep banner dead
    var obs = new MutationObserver(killBanner);
    obs.observe(document.documentElement, {
      subtree: true, childList: true,
      attributes: true, attributeFilter: ['style']
    });
    window.addEventListener('load', killBanner);
    setInterval(killBanner, 2000); // belt-and-suspenders

    // Build custom dropdown for each container's nav-wrap parent
    containers.forEach(function (container) {
      var wrapper = container.closest('.gt-nav-wrap, .translate-wrap');
      if (wrapper) buildDropdown(wrapper);
    });

    // Only load Google Translate immediately if a non-English language is active;
    // otherwise lazy-load when the user clicks the language dropdown.
    var gtCookie = (document.cookie.match(/(?:^|;\s*)googtrans=([^;]+)/) || [])[1] || '';
    if (gtCookie && !gtCookie.endsWith('/en')) {
      initGTWidget();
    }
  }

  // Run after DOM ready
  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
  } else {
    init();
  }

  // Ensure collapsed-sidebar hover tooltips & responsive helpers load on standalone pages
  if (!window.__sbResponsiveLoaded && !document.querySelector('script[src*="sidebar-responsive.js"]')) {
    var s = document.createElement('script');
    s.src = '/js/sidebar-responsive.js';
    s.defer = true;
    document.head.appendChild(s);
  }

})();
