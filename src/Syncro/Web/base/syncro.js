/*
  Ponte entre a página e o C# (JanelaHtml.cs) e utilidades comuns das janelas do Syncro.

  Syncro.chamar("metodo", dados)  -> Promise com o que o C# devolver (erro vira rejeição com a mensagem)
  Syncro.ao("evento", funcao)      -> recebe eventos mandados pelo C# (ex.: "tema")
  Syncro.aviso(texto, erro)        -> aviso temporário no pé da janela
  Syncro.el(tag, atributos, ...filhos) -> cria elementos sem innerHTML (texto da planilha nunca vira HTML)
  Syncro.opcoes(select, valores, manter) -> preenche uma lista de seleção
  Syncro.normalizar(texto)         -> maiúsculas sem acento, para comparar

  Carregue no <head> (sem defer): o tema é aplicado antes de a página aparecer.
*/
(function () {
  "use strict";

  var raiz = document.documentElement;
  var tema = new URLSearchParams(location.search).get("tema");
  raiz.dataset.tema = tema === "Escuro" || tema === "Azul" ? tema : "Claro";

  var webview = window.chrome && window.chrome.webview;
  var sequencia = 0;
  var pendentes = {};
  var ouvintes = {};

  if (webview) {
    webview.addEventListener("message", function (e) {
      var m = e.data || {};
      if (m.tipo === "resposta") {
        var p = pendentes[m.id];
        if (!p) return;
        delete pendentes[m.id];
        if (m.ok) p.ok(m.dados); else p.falha(new Error(m.erro || "Erro desconhecido"));
      } else if (m.tipo === "evento") {
        (ouvintes[m.nome] || []).forEach(function (f) { try { f(m.dados); } catch (x) { console.error(x); } });
      }
    });
  }

  function chamar(metodo, dados) {
    return new Promise(function (ok, falha) {
      if (!webview) { falha(new Error("Página aberta fora do Syncro.")); return; }
      var id = ++sequencia;
      pendentes[id] = { ok: ok, falha: falha };
      webview.postMessage({ id: id, metodo: metodo, dados: dados === undefined ? null : dados });
    });
  }

  function ao(evento, funcao) {
    (ouvintes[evento] = ouvintes[evento] || []).push(funcao);
  }

  ao("tema", function (t) { raiz.dataset.tema = t; });

  // ------------------------------------------------------------------ elementos

  function el(tag, atributos) {
    var e = document.createElement(tag);
    var a = atributos || {};
    Object.keys(a).forEach(function (k) {
      var v = a[k];
      if (v === null || v === undefined || v === false) return;
      if (k === "texto") e.textContent = v;
      else if (k === "classe") e.className = v;
      else if (k.indexOf("ao") === 0 && typeof v === "function") e.addEventListener(k.substring(2).toLowerCase(), v);
      else if (v === true) e.setAttribute(k, "");
      else e.setAttribute(k, v);
    });
    for (var i = 2; i < arguments.length; i++) {
      var f = arguments[i];
      if (f === null || f === undefined || f === false) continue;
      if (Array.isArray(f)) f.forEach(function (x) { if (x) e.appendChild(typeof x === "string" ? document.createTextNode(x) : x); });
      else e.appendChild(typeof f === "string" ? document.createTextNode(f) : f);
    }
    return e;
  }

  function normalizar(texto) {
    return String(texto || "").normalize("NFD").replace(/[̀-ͯ]/g, "").trim().toUpperCase();
  }

  function opcoes(select, valores, manter) {
    var anterior = manter ? select.value : "";
    select.textContent = "";
    select.appendChild(el("option", { value: "" }));
    valores.forEach(function (v) { select.appendChild(el("option", { value: v, texto: v })); });
    select.disabled = valores.length === 0;
    if (anterior && valores.indexOf(anterior) >= 0) select.value = anterior;
  }

  // ------------------------------------------------------------------ aviso temporário

  var toast = null, tempo = null;
  function aviso(texto, erro) {
    if (!toast) { toast = el("div", { classe: "toast", role: "status" }); document.body.appendChild(toast); }
    toast.textContent = texto;
    toast.className = "toast" + (erro ? " erro" : "");
    toast.hidden = false;
    clearTimeout(tempo);
    tempo = setTimeout(function () { toast.hidden = true; }, erro ? 7000 : 3200);
  }

  // ------------------------------------------------------------------ marca

  var SVG = "http://www.w3.org/2000/svg";
  // Check da Cadari (geometria do guia de identidade visual, seção 4.4).
  function check(classe) {
    var s = document.createElementNS(SVG, "svg");
    s.setAttribute("viewBox", "0 0 0.92 1");
    s.setAttribute("preserveAspectRatio", "xMinYMin meet");
    s.setAttribute("class", classe || "check");
    s.setAttribute("aria-hidden", "true");
    [["0,0.5 0.26,0.5 0.35,0.72 0.227,1", "#AA9978"], ["0.67,0 0.918,0 0.477,1 0.227,1", "#BCA985"]].forEach(function (p) {
      var pol = document.createElementNS(SVG, "polygon");
      pol.setAttribute("points", p[0]);
      pol.setAttribute("fill", p[1]);
      s.appendChild(pol);
    });
    return s;
  }

  // ------------------------------------------------------------------ comportamento padrão

  // Listas de seleção (seção 13.8): rolagem do mouse troca o item; letras digitadas buscam sem acento.
  var busca = "", ultimaTecla = 0;
  function melhorarSelect(sel) {
    sel.addEventListener("wheel", function (e) {
      if (sel.disabled || document.activeElement !== sel && !sel.matches(":hover")) return;
      e.preventDefault();
      var i = sel.selectedIndex + (e.deltaY > 0 ? 1 : -1);
      if (i < 0 || i >= sel.options.length) return;
      sel.selectedIndex = i;
      sel.dispatchEvent(new Event("change", { bubbles: true }));
    }, { passive: false });

    sel.addEventListener("keydown", function (e) {
      if (e.key.length !== 1 || e.ctrlKey || e.altKey || e.metaKey) return;
      e.preventDefault();
      var agora = Date.now();
      var letra = normalizar(e.key);
      var repetida = busca === letra && agora - ultimaTecla < 800;
      busca = agora - ultimaTecla < 800 && !repetida ? busca + letra : letra;
      ultimaTecla = agora;
      var n = sel.options.length, inicio = repetida ? sel.selectedIndex + 1 : 0;
      for (var k = 0; k < n; k++) {
        var i = (inicio + k) % n;
        if (normalizar(sel.options[i].text).indexOf(busca) === 0) {
          if (i !== sel.selectedIndex) {
            sel.selectedIndex = i;
            sel.dispatchEvent(new Event("change", { bubbles: true }));
          }
          return;
        }
      }
    });
  }

  document.addEventListener("DOMContentLoaded", function () {
    document.querySelectorAll("select").forEach(melhorarSelect);
  });

  // Esc fecha a janela (como nas janelas WPF do Syncro), menos quando uma lista está aberta.
  document.addEventListener("keydown", function (e) {
    if (e.key !== "Escape" || e.defaultPrevented) return;
    if (document.activeElement && document.activeElement.tagName === "SELECT") return;
    chamar("fechar").catch(function () { });
  });

  window.Syncro = {
    chamar: chamar,
    ao: ao,
    aviso: aviso,
    el: el,
    opcoes: opcoes,
    normalizar: normalizar,
    check: check,
  };
})();
