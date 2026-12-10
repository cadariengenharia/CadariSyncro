/*
  Personalização de Rotinas (decisão 0007): rotinas Dynamo próprias na aba Personalização, aba Sy-BIM e atalhos.
  Métodos do C# (PersonalizacaoRotinasJanela.cs): iniciar, escolherDyn, escolherIcone, adicionar, renomear,
  trocarIcone, remover, mostrarSyBim, atalhos, abrirPasta.
*/
(function () {
  "use strict";
  var S = window.Syncro, el = S.el;
  var $ = function (id) { return document.getElementById(id); };

  var estado = null;
  var novo = null;          // prévia do .dyn escolhido
  var iconeNovo = null;     // { caminho, icone }
  var editando = null;      // id da rotina com o nome em edição
  var iconePadrao = null;   // data URI do ícone padrão (vem com as rotinas)

  function chamar(metodo, dados) {
    return S.chamar(metodo, dados).catch(function (e) { S.aviso(e.message, true); throw e; });
  }

  // ------------------------------------------------------------------ desenho

  function mostrar(e) {
    if (!e) return;
    estado = e;
    iconePadrao = e.iconePadrao;
    desenharProprias();
    desenharAbas();
    var alerta = $("alerta");
    alerta.textContent = "";
    if (e.problemas && e.problemas.length) {
      alerta.appendChild(el("span", { texto: "Rotinas ignoradas: " + e.problemas.join(" · ") }));
    }
    alerta.hidden = !alerta.firstChild;
  }

  function desenharProprias() {
    var lista = $("proprias");
    lista.textContent = "";
    var rotinas = estado.proprias || [];
    $("contProprias").textContent = rotinas.length ? String(rotinas.length) : "";
    if (!rotinas.length) {
      lista.appendChild(el("div", { classe: "vazio", texto: "Nenhuma rotina ainda. Escolha um .dyn ao lado para criar o primeiro botão." }));
      return;
    }
    rotinas.forEach(function (r) {
      var nome;
      if (editando === r.id) {
        nome = el("input", { type: "text", value: r.nome, maxlength: "60" });
        nome.addEventListener("keydown", function (ev) {
          if (ev.key === "Enter") salvarNome(r.id, nome.value);
          if (ev.key === "Escape") { ev.stopPropagation(); editando = null; desenharProprias(); }
        });
        setTimeout(function () { nome.focus(); nome.select(); }, 0);
      } else {
        nome = el("div", { classe: "nome", texto: r.nome, title: r.nome });
      }
      var situacao = !r.existe ? el("span", { classe: "etiqueta erro", texto: "arquivo não encontrado" })
        : r.oculta ? el("span", { classe: "etiqueta", texto: "outra versão do Revit" }) : null;
      var item = el("div", { classe: "item rotina" + (estado.foco === r.id ? " foco" : "") },
        el("img", { src: r.icone, alt: "" }),
        el("div", { classe: "textos" }, nome, el("div", { classe: "meta", texto: r.arquivo, title: r.arquivo })),
        situacao,
        el("div", { classe: "acoes" },
          editando === r.id
            ? el("button", { classe: "botao fantasma", texto: "Salvar", aoClick: function () { salvarNome(r.id, nome.value); } })
            : el("button", { classe: "botao fantasma", texto: "Renomear", aoClick: function () { editando = r.id; desenharProprias(); } }),
          el("button", { classe: "botao fantasma", texto: "Ícone", title: "Escolher outra imagem", aoClick: function () { trocarIcone(r.id); } }),
          r.usaPadrao ? null : el("button", { classe: "botao fantasma", texto: "Padrão", title: "Voltar ao ícone padrão", aoClick: function () { iconeDoPadrao(r.id); } }),
          el("button", { classe: "botao fantasma", texto: "Pasta", title: "Mostrar o .dyn no Explorer", disabled: !r.existe, aoClick: function () { chamar("abrirPasta", { id: r.id }); } }),
          el("button", { classe: "botao fantasma", texto: "Remover", aoClick: function () { remover(r.id); } })));
      lista.appendChild(item);
    });
  }

  function desenharAbas() {
    var d = estado.disciplinas || [];
    var info = $("infoAbas");
    info.textContent = "";
    info.appendChild(el("div", null, "Suas disciplinas: ", el("b", { texto: d.length ? d.join(", ") : "nenhuma na lista da equipe" })));
    info.appendChild(el("div", null, "Abas por disciplina: ", el("b", { texto: (estado.abas || []).length ? estado.abas.join(", ") : "nenhuma" })));
    var opt = $("optSyBim");
    opt.checked = estado.syBimEquipe || estado.mostrarSyBim;
    opt.disabled = estado.syBimEquipe;
    $("notaSyBim").textContent = estado.syBimEquipe
      ? "Você já vê a Sy-BIM pela lista da equipe."
      : estado.mostrarSyBim && estado.syBimMontada ? "Ao desligar, a aba some quando o Revit for reaberto." : "";
  }

  function desenharNovo() {
    $("semArquivo").hidden = !!novo;
    $("comArquivo").hidden = !novo;
    if (!novo) return;
    $("arquivo").textContent = novo.arquivo;
    $("iconeNovo").src = iconeNovo ? iconeNovo.icone : (iconePadrao || "");
    $("iconeNovo").hidden = !iconeNovo && !iconePadrao;
    $("btnIconePadraoNovo").hidden = !iconeNovo;

    var info = $("infoDyn");
    info.textContent = "";
    if (novo.versaoDynamo) info.appendChild(el("div", null, "Salva no Dynamo ", el("b", { texto: novo.versaoDynamo })));
    if (novo.pacotes) {
      info.appendChild(el("div", null, "Pacotes: ", el("b", { texto: novo.pacotes.length ? novo.pacotes.join(", ") : "nenhum" })));
      if (novo.pacotes.length) info.appendChild(el("div", { texto: "Os que faltarem são baixados na hora de rodar." }));
    }
    if (novo.comJanela) info.appendChild(el("div", { texto: "Abre janelas (Data-Shapes) para você preencher." }));

    var alerta = $("alertaDyn");
    alerta.textContent = novo.equipe || novo.erro || "";
    alerta.hidden = !alerta.textContent;
    $("btnAdicionar").disabled = !!novo.equipe;
  }

  // ------------------------------------------------------------------ ações

  function salvarNome(id, nome) {
    chamar("renomear", { id: id, nome: nome }).then(function (e) { editando = null; mostrar(e); S.aviso("Nome trocado."); });
  }

  function trocarIcone(id) {
    chamar("escolherIcone").then(function (img) {
      if (!img) return;
      return chamar("trocarIcone", { id: id, icone: img.caminho }).then(function (e) { mostrar(e); S.aviso("Ícone trocado."); });
    });
  }

  function iconeDoPadrao(id) {
    chamar("trocarIcone", { id: id, icone: null }).then(function (e) { mostrar(e); });
  }

  function remover(id) {
    chamar("remover", { id: id }).then(function (e) { if (e) { mostrar(e); S.aviso("Rotina removida da aba."); } });
  }

  $("btnEscolher").addEventListener("click", function () {
    chamar("escolherDyn").then(function (p) {
      if (!p) return;
      novo = p;
      iconeNovo = null;
      $("nome").value = p.nome || "";
      desenharNovo();
      $("nome").focus();
    });
  });

  $("btnOutro").addEventListener("click", function () { $("btnEscolher").click(); });

  $("btnIconeNovo").addEventListener("click", function () {
    chamar("escolherIcone").then(function (img) { if (img) { iconeNovo = img; desenharNovo(); } });
  });

  $("btnIconePadraoNovo").addEventListener("click", function () { iconeNovo = null; desenharNovo(); });

  $("btnAdicionar").addEventListener("click", function () {
    if (!novo) return;
    var botao = $("btnAdicionar");
    botao.disabled = true;
    chamar("adicionar", { arquivo: novo.arquivo, nome: $("nome").value, icone: iconeNovo ? iconeNovo.caminho : null })
      .then(function (r) {
        novo = null;
        iconeNovo = null;
        mostrar(r.estado);
        desenharNovo();
        S.aviso("Botão criado na aba Personalização.");
      })
      .catch(function () { /* aviso já mostrado */ })
      .then(function () { botao.disabled = false; });
  });

  $("nome").addEventListener("keydown", function (ev) { if (ev.key === "Enter") $("btnAdicionar").click(); });

  $("optSyBim").addEventListener("change", function () {
    chamar("mostrarSyBim", { valor: $("optSyBim").checked }).then(mostrar).catch(function () { desenharAbas(); });
  });

  $("btnAtalhos").addEventListener("click", function () { chamar("atalhos"); });

  chamar("iniciar").then(mostrar);
})();
