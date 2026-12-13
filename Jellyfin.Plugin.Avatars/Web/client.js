/*
 * Jellyfin-Plugin "Avatare" - Web-Skript.
 * Idee und Bildquelle: kalibrado/jf-avatars (MIT). Neu geschrieben: nutzt den ApiClient von Jellyfin Web
 * und die Endpunkte des Plugins (/JfAvatars/...), wird per File Transformation automatisch eingebunden.
 */
(function () {
  'use strict';
  if (window.__jfAvatarsLoaded) { return; }
  window.__jfAvatarsLoaded = true;

  var TEXTS = {
    en: { open: 'Choose avatar', title: 'Choose an avatar', search: 'Search', all: 'All categories', cancel: 'Cancel', apply: 'Apply', saving: 'Saving...', done: 'Avatar changed', error: 'Avatar could not be saved', loading: 'Loading...', none: 'No avatars found' },
    de: { open: 'Avatar auswählen', title: 'Avatar auswählen', search: 'Suchen', all: 'Alle Kategorien', cancel: 'Abbrechen', apply: 'Übernehmen', saving: 'Speichere...', done: 'Avatar geändert', error: 'Avatar konnte nicht gespeichert werden', loading: 'Lade...', none: 'Keine Avatare gefunden' },
    fr: { open: 'Choisir un avatar', title: 'Choisir un avatar', search: 'Rechercher', all: 'Toutes les catégories', cancel: 'Annuler', apply: 'Valider', saving: 'Enregistrement...', done: 'Avatar modifié', error: 'Erreur lors de l’enregistrement', loading: 'Chargement...', none: 'Aucun avatar' },
    es: { open: 'Elegir avatar', title: 'Elegir un avatar', search: 'Buscar', all: 'Todas las categorías', cancel: 'Cancelar', apply: 'Aplicar', saving: 'Guardando...', done: 'Avatar cambiado', error: 'No se pudo guardar el avatar', loading: 'Cargando...', none: 'Sin avatares' }
  };
  var lang = String(navigator.language || 'en').slice(0, 2);
  function t(k) { return (TEXTS[lang] || TEXTS.en)[k] || TEXTS.en[k]; }

  function api() { return window.ApiClient; }
  function url(path) { var c = api(); return c && c.getUrl ? c.getUrl(path) : '../' + path; }
  function clean(s) { return String(s == null ? '' : s).replace(/"/g, ''); }

  function authHeader() {
    var c = api();
    if (!c || !c.accessToken) { return ''; }
    var parts = [
      'Client="' + clean(c.appName ? c.appName() : 'Jellyfin Web') + '"',
      'Device="' + clean(c.deviceName ? c.deviceName() : 'Browser') + '"',
      'DeviceId="' + clean(c.deviceId ? c.deviceId() : '') + '"',
      'Version="' + clean(c.appVersion ? c.appVersion() : '') + '"',
      'Token="' + clean(c.accessToken()) + '"'
    ];
    return 'MediaBrowser ' + parts.join(', ');
  }

  function userIdFromHash() {
    var h = location.hash || '';
    var q = h.indexOf('?');
    var id = new URLSearchParams(q >= 0 ? h.slice(q + 1) : '').get('userId');
    if (id) { return id; }
    var c = api();
    return c && c.getCurrentUserId ? c.getCurrentUserId() : null;
  }

  function injectStyle() {
    if (document.getElementById('jfa-style')) { return; }
    var s = document.createElement('style');
    s.id = 'jfa-style';
    s.textContent =
      '#jfa-backdrop{position:fixed;inset:0;background:rgba(0,0,0,.7);z-index:99998}' +
      '#jfa-modal{position:fixed;inset:0;margin:auto;z-index:99999;width:min(900px,94vw);height:min(720px,88vh);display:flex;flex-direction:column;background:#1e1e1e;color:#eee;border-radius:12px;box-shadow:0 10px 40px rgba(0,0,0,.6);overflow:hidden}' +
      '#jfa-modal header{flex:none;padding:14px 18px;font-size:1.2rem;font-weight:600;border-bottom:1px solid rgba(255,255,255,.1)}' +
      '#jfa-modal .jfa-bar{flex:none;display:flex;gap:10px;padding:12px 18px;flex-wrap:wrap}' +
      '#jfa-modal .jfa-bar input,#jfa-modal .jfa-bar select{flex:1 1 200px;padding:9px 10px;border-radius:6px;border:1px solid rgba(255,255,255,.2);background:#2a2a2a;color:#eee;font-size:1rem}' +
      '#jfa-grid{flex:1 1 0;min-height:0;overflow-y:auto;display:grid;grid-template-columns:repeat(auto-fill,96px);grid-auto-rows:96px;justify-content:center;gap:12px;padding:8px 18px 14px;align-content:start}' +
      '#jfa-grid .jfa-item{box-sizing:border-box;width:96px;height:96px;margin:0;padding:0;border-radius:50%;overflow:hidden;cursor:pointer;border:3px solid transparent;opacity:.75;transition:opacity .15s,transform .15s;background:#2a2a2a;position:relative}' +
      '#jfa-grid .jfa-item:hover{opacity:1;transform:scale(1.05)}' +
      '#jfa-grid .jfa-item.sel{opacity:1;border-color:#00a4dc}' +
      '#jfa-grid .jfa-item img{position:absolute;inset:0;width:100%;height:100%;max-width:none;max-height:none;margin:0;object-fit:cover;display:block;border-radius:50%}' +
      '#jfa-modal .jfa-msg{grid-column:1/-1;text-align:center;padding:30px;opacity:.7}' +
      '#jfa-modal footer{flex:none;display:flex;justify-content:flex-end;gap:10px;padding:12px 18px;border-top:1px solid rgba(255,255,255,.1)}' +
      '#jfa-modal footer button{padding:9px 20px;border-radius:6px;border:0;font-size:1rem;cursor:pointer}' +
      '#jfa-apply{background:#00a4dc;color:#fff}#jfa-apply[disabled]{opacity:.4;cursor:default}' +
      '#jfa-cancel{background:#3a3a3a;color:#eee}' +
      '#jfa-toast{position:fixed;left:50%;bottom:40px;transform:translateX(-50%);z-index:100000;background:#222;color:#fff;padding:12px 22px;border-radius:8px;box-shadow:0 4px 20px rgba(0,0,0,.5)}';
    document.head.appendChild(s);
  }

  function toast(text) {
    var old = document.getElementById('jfa-toast');
    if (old) { old.remove(); }
    var d = document.createElement('div');
    d.id = 'jfa-toast';
    d.textContent = text;
    document.body.appendChild(d);
    setTimeout(function () { d.remove(); }, 3500);
  }

  var catalogPromise = null;
  function loadCatalog() {
    if (!catalogPromise) {
      catalogPromise = fetch(url('JfAvatars/Catalog'), { headers: { Authorization: authHeader() } })
        .then(function (r) { if (!r.ok) { throw new Error('HTTP ' + r.status); } return r.json(); })
        .catch(function (e) { catalogPromise = null; throw e; });
    }
    return catalogPromise;
  }

  function blobToBase64(blob) {
    return new Promise(function (resolve, reject) {
      var fr = new FileReader();
      fr.onloadend = function () { resolve(String(fr.result).split(',')[1] || ''); };
      fr.onerror = reject;
      fr.readAsDataURL(blob);
    });
  }

  // Setzt das Profilbild. Je nach Jellyfin-Version gelten andere Pfade/Formate, daher mehrere Versuche.
  function uploadAvatar(userId, imageId) {
    return fetch(url('JfAvatars/Image/' + imageId))
      .then(function (r) { if (!r.ok) { throw new Error('Bild HTTP ' + r.status); } return r.blob(); })
      .then(function (blob) {
        return blobToBase64(blob).then(function (b64) {
          var type = blob.type || 'image/png';
          var tries = [
            { u: 'UserImage?userId=' + encodeURIComponent(userId), body: b64 },
            { u: 'Users/' + encodeURIComponent(userId) + '/Images/Primary', body: b64 },
            { u: 'UserImage?userId=' + encodeURIComponent(userId), body: blob }
          ];
          var last = 'unbekannt';
          var chain = Promise.resolve(false);
          tries.forEach(function (tr) {
            chain = chain.then(function (ok) {
              if (ok) { return true; }
              return fetch(url(tr.u), { method: 'POST', headers: { Authorization: authHeader(), 'Content-Type': type }, body: tr.body })
                .then(function (r) { if (!r.ok) { last = 'HTTP ' + r.status; } return r.ok; })
                .catch(function (e) { last = String(e); return false; });
            });
          });
          return chain.then(function (ok) {
            if (!ok) { throw new Error(last); }
            return URL.createObjectURL(blob);
          });
        });
      });
  }

  function refreshImages(userId, blobUrl) {
    var bg = "url('" + blobUrl + "')";
    var big = document.getElementById('image');
    if (big) { big.style.backgroundImage = bg; }
    var c = api();
    if (c && c.getCurrentUserId && c.getCurrentUserId() === userId) {
      var btn = document.querySelector('.headerUserButton');
      if (btn) {
        btn.innerHTML = '<div class="headerButton headerButtonRight paper-icon-button-light headerUserButtonRound" style="background-image:' + bg + ';"></div>';
      }
    }
  }

  function openModal() {
    injectStyle();
    var userId = userIdFromHash();
    var selected = null;
    var filtered = [];
    var shown = 0;
    var CHUNK = 90;

    var backdrop = document.createElement('div');
    backdrop.id = 'jfa-backdrop';
    var modal = document.createElement('div');
    modal.id = 'jfa-modal';

    var head = document.createElement('header');
    head.textContent = t('title');
    var bar = document.createElement('div');
    bar.className = 'jfa-bar';
    var search = document.createElement('input');
    search.type = 'search';
    search.placeholder = t('search');
    var folder = document.createElement('select');
    var optAll = document.createElement('option');
    optAll.value = '';
    optAll.textContent = t('all');
    folder.appendChild(optAll);
    bar.appendChild(search);
    bar.appendChild(folder);

    var grid = document.createElement('div');
    grid.id = 'jfa-grid';

    var foot = document.createElement('footer');
    var cancel = document.createElement('button');
    cancel.id = 'jfa-cancel';
    cancel.type = 'button';
    cancel.textContent = t('cancel');
    var apply = document.createElement('button');
    apply.id = 'jfa-apply';
    apply.type = 'button';
    apply.textContent = t('apply');
    apply.disabled = true;
    foot.appendChild(cancel);
    foot.appendChild(apply);

    modal.appendChild(head);
    modal.appendChild(bar);
    modal.appendChild(grid);
    modal.appendChild(foot);
    document.body.appendChild(backdrop);
    document.body.appendChild(modal);

    function close() {
      document.removeEventListener('keydown', onKey);
      backdrop.remove();
      modal.remove();
    }
    function onKey(e) { if (e.key === 'Escape') { close(); } }
    document.addEventListener('keydown', onKey);
    backdrop.addEventListener('click', close);
    cancel.addEventListener('click', close);

    function message(text) {
      grid.innerHTML = '';
      var m = document.createElement('div');
      m.className = 'jfa-msg';
      m.textContent = text;
      grid.appendChild(m);
    }

    var items = [];
    function more() {
      var end = Math.min(shown + CHUNK, filtered.length);
      for (; shown < end; shown++) {
        (function (it) {
          var d = document.createElement('div');
          d.className = 'jfa-item';
          d.title = it.n;
          var img = document.createElement('img');
          img.loading = 'lazy';
          img.alt = '';
          img.src = url('JfAvatars/Image/' + it.i);
          d.appendChild(img);
          d.addEventListener('click', function () {
            var prev = grid.querySelector('.jfa-item.sel');
            if (prev) { prev.classList.remove('sel'); }
            d.classList.add('sel');
            selected = it.i;
            apply.disabled = false;
          });
          if (selected === it.i) { d.classList.add('sel'); }
          grid.appendChild(d);
        })(filtered[shown]);
      }
    }
    function render() {
      var q = search.value.trim().toLowerCase();
      var f = folder.value;
      filtered = items.filter(function (it) {
        return (!f || it.f === f) && (!q || it.n.toLowerCase().indexOf(q) >= 0 || it.f.toLowerCase().indexOf(q) >= 0);
      });
      grid.innerHTML = '';
      grid.scrollTop = 0;
      shown = 0;
      if (!filtered.length) { message(t('none')); return; }
      more();
    }
    grid.addEventListener('scroll', function () {
      if (shown < filtered.length && grid.scrollTop + grid.clientHeight > grid.scrollHeight - 400) { more(); }
    });
    var timer = null;
    search.addEventListener('input', function () { clearTimeout(timer); timer = setTimeout(render, 200); });
    folder.addEventListener('change', render);

    apply.addEventListener('click', function () {
      if (selected === null || !userId) { return; }
      apply.disabled = true;
      apply.textContent = t('saving');
      uploadAvatar(userId, selected).then(function (blobUrl) {
        refreshImages(userId, blobUrl);
        document.dispatchEvent(new CustomEvent('jf-avatars-selected', { detail: { userId: userId, imageId: selected } }));
        close();
        toast(t('done'));
      }).catch(function (e) {
        console.error('[JF-AVATARS]', e);
        apply.disabled = false;
        apply.textContent = t('apply');
        toast(t('error') + ' (' + (e && e.message ? e.message : e) + ')');
      });
    });

    message(t('loading'));
    loadCatalog().then(function (cat) {
      items = cat.items || cat.Items || [];
      (cat.folders || cat.Folders || []).forEach(function (f) {
        var o = document.createElement('option');
        o.value = f;
        o.textContent = f;
        folder.appendChild(o);
      });
      render();
    }).catch(function (e) {
      console.error('[JF-AVATARS]', e);
      message(t('error') + ' (' + (e && e.message ? e.message : e) + ')');
    });
  }

  function tryInject() {
    if (!/userprofile/i.test(location.hash || '')) { return; }
    var del = document.getElementById('btnDeleteImage');
    if (!del || document.getElementById('jfa-open')) { return; }
    var b = document.createElement('button');
    b.id = 'jfa-open';
    b.type = 'button';
    b.className = 'raised emby-button';
    b.textContent = t('open');
    b.addEventListener('click', openModal);
    del.parentNode.insertBefore(b, del);
  }

  var pending = null;
  function schedule() {
    if (pending) { return; }
    pending = setTimeout(function () { pending = null; tryInject(); }, 150);
  }

  new MutationObserver(schedule).observe(document.body, { childList: true, subtree: true });
  window.addEventListener('hashchange', schedule);
  schedule();
})();
