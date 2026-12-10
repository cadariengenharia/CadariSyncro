/*
  Janelinha do Ctrl+clique num botão da aba Personalização (decisão 0007): trocar ícone, renomear ou remover.
  Usa os mesmos métodos da Personalização de Rotinas (PersonalizacaoRotinasJanela.cs).
*/
(function () {
  "use strict";
  var S = window.Syncro;
  var $ = function (id) { return document.getElementById(id); };
  var rotina = null;

  function chamar(metodo, dados) {
    return S.chamar(metodo, dados).catch(function (e) { S.aviso(e.message, true); throw e; });
  }

  function mostrar(e) {
    if (!e) return;
    rotina = (e.proprias || []).filter(function (r) { return r.id === e.foco; })[0] || null;
    if (!rotina) { S.chamar("fechar"); return; }
    $("icone").src = rotina.icone || e.iconePadrao || "";
    $("arquivo").textContent = rotina.arquivo;
    if (document.activeElement !== $("nome")) $("nome").value = rotina.nome;
    $("btnPadrao").hidden = rotina.usaPadrao;
    var alerta = $("alerta");
    alerta.textContent = rotina.existe ? "" : "O arquivo .dyn não foi encontrado. Remova a rotina ou adicione de novo pela Personalização de Rotinas.";
    alerta.hidden = rotina.existe;
  }

  $("btnSalvar").addEventListener("click", function () {
    chamar("renomear", { id: rotina.id, nome: $("nome").value }).then(function (e) { mostrar(e); S.aviso("Nome trocado."); });
  });
  $("nome").addEventListener("keydown", function (ev) { if (ev.key === "Enter") $("btnSalvar").click(); });

  $("btnIcone").addEventListener("click", function () {
    chamar("escolherIcone").then(function (img) {
      if (!img) return;
      return chamar("trocarIcone", { id: rotina.id, icone: img.caminho }).then(function (e) { mostrar(e); S.aviso("Ícone trocado."); });
    });
  });

  $("btnPadrao").addEventListener("click", function () {
    chamar("trocarIcone", { id: rotina.id, icone: null }).then(mostrar);
  });

  $("btnAtalho").addEventListener("click", function () { chamar("atalhos"); });

  $("btnRemover").addEventListener("click", function () {
    chamar("remover", { id: rotina.id }).then(function (e) { if (e) S.chamar("fechar"); });
  });

  chamar("iniciar").then(mostrar);
})();
