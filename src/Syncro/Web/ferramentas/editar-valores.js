/*
  Editar valores: muda o valor de um parâmetro em vários elementos de uma vez, com prévia antes de gravar.
  A página só guarda as escolhas e desenha; a lista de elementos, o filtro e a prévia são calculados no C#
  (EditarValoresJanela.cs, com TransformacaoTexto, FiltroValor e Numeracao do Syncro.Nucleo).
  Métodos do C#: iniciar, escopo, categorias, parametro, filtrar, previa, montar, selecionar, aplicar.
*/
(function () {
  "use strict";
  var S = window.Syncro, el = S.el;
  var $ = function (id) { return document.getElementById(id); };

  // Índices de TransformacaoTexto.Nomes (C#), na mesma ordem do enum TipoTransformacao.
  var DEFINIR = 0, SUBSTITUIR = 1, PREFIXO = 2, SUFIXO = 3;
  var NUMERAR = -1;            // último item da lista de operações (definido em iniciar)
  var FILTROS_SEM_TEXTO = [0, 6, 7]; // Todos, Vazio, Não vazio

  var escopo = "";
  var categorias = [];         // { id, texto, marcado }
  var linhas = [];             // { id, categoria, familiaTipo, quantidade, atual, novo, editado, tr, input }
  var ocupado = false;
  var fila = Promise.resolve();

  // Chamadas ao C# uma de cada vez, na ordem (umas rodam na fila do Revit, outras na hora).
  function chamar(metodo, dados) {
    var p = fila.then(function () { return S.chamar(metodo, dados); });
    fila = p.catch(function () { });
    return p;
  }

  function erro(e) { S.aviso(e && e.message ? e.message : String(e), true); }

  function inteiro(id) { return parseInt($(id).value, 10) || 0; }

  // ------------------------------------------------------------------ escolhas da tela

  function filtro() {
    return { modo: inteiro("filtroModo"), texto: $("filtroTexto").value, maiusculas: $("filtroMaiusculas").checked };
  }

  function operacao() {
    return {
      tipo: inteiro("operacao"),
      texto: $("texto").value,
      substituto: $("substituto").value,
      maiusculas: $("maiusculas").checked,
      prefixo: $("numPrefixo").value,
      inicio: $("numInicio").value,
      passo: $("numPasso").value,
      digitos: $("numDigitos").value,
    };
  }

  function preencherLista(select, nomes) {
    select.textContent = "";
    nomes.forEach(function (n, i) { select.appendChild(el("option", { value: String(i), texto: n })); });
  }

  // ------------------------------------------------------------------ onde e categorias

  function mudarEscopo(novo) {
    escopo = novo;
    document.querySelectorAll("#escopo .botao").forEach(function (b) {
      b.classList.toggle("primario", b.dataset.escopo === novo);
    });
    var lista = $("categorias");
    lista.textContent = "";
    lista.appendChild(el("div", { classe: "carregando", texto: "Lendo elementos..." }));
    chamar("escopo", { escopo: novo }).then(function (r) {
      categorias = r.categorias;
      mostrarCategorias();
      mostrarParametros(r);
    }).catch(erro);
  }

  function mostrarCategorias() {
    var lista = $("categorias");
    lista.textContent = "";
    if (!categorias.length) {
      lista.appendChild(el("div", { classe: "vazio", texto: escopo === "Selecao" ? "Nada selecionado no Revit." : "Nenhum elemento encontrado." }));
      return;
    }
    categorias.forEach(function (c) {
      var caixa = el("input", { type: "checkbox", tabindex: "-1" });
      caixa.checked = c.marcado;
      var linha = el("div", { classe: "item" + (c.marcado ? "" : " desligado") }, caixa, el("span", { texto: c.texto }));
      linha.addEventListener("click", function () {
        c.marcado = !c.marcado;
        caixa.checked = c.marcado;
        linha.classList.toggle("desligado", !c.marcado);
        mudarCategorias();
      });
      lista.appendChild(linha);
    });
  }

  function mudarCategorias() {
    var marcadas = categorias.filter(function (c) { return c.marcado; }).map(function (c) { return c.id; });
    chamar("categorias", { marcadas: marcadas, incluirTipo: $("incluirTipo").checked }).then(mostrarParametros).catch(erro);
  }

  /** Lista de parâmetros; se o escolhido sumiu, limpa a tabela. */
  function mostrarParametros(r) {
    var sel = $("parametro");
    S.opcoes(sel, r.parametros, false);
    sel.value = r.parametro || "";
    $("status").textContent = r.elementos + " elemento(s) nas categorias marcadas.";
    if (!r.parametro) mostrarLinhas({ linhas: [], novos: [], resumoFiltro: "" });
    else escolherParametro();
  }

  // ------------------------------------------------------------------ parâmetro, filtro e prévia

  function escolherParametro() {
    var rotulo = $("parametro").value;
    if (!rotulo) { mostrarLinhas({ linhas: [], novos: [], resumoFiltro: "" }); return; }
    var vazio = $("gradeVazia");
    vazio.className = "carregando";
    vazio.textContent = "Lendo valores...";
    vazio.hidden = false;
    chamar("parametro", { parametro: rotulo, filtro: filtro(), operacao: operacao() }).then(mostrarLinhas).catch(erro);
  }

  function filtrar() {
    ajustarFiltro();
    chamar("filtrar", { filtro: filtro(), operacao: operacao() }).then(mostrarLinhas).catch(erro);
  }

  var espera = null;
  function previa() {
    clearTimeout(espera);
    espera = setTimeout(function () {
      chamar("previa", { operacao: operacao() }).then(function (r) { mostrarNovos(r.novos); }).catch(erro);
    }, 120);
  }

  function ajustarFiltro() {
    var usaTexto = FILTROS_SEM_TEXTO.indexOf(inteiro("filtroModo")) < 0;
    $("filtroTexto").disabled = !usaTexto;
    $("filtroMaiusculas").disabled = !usaTexto;
  }

  function ajustarOperacao() {
    var tipo = inteiro("operacao");
    var numerar = tipo === NUMERAR;
    $("painelNumerar").hidden = !numerar;
    $("painelSubstituir").hidden = tipo !== SUBSTITUIR;
    $("painelTexto").hidden = !(tipo === DEFINIR || tipo === SUBSTITUIR || tipo === PREFIXO || tipo === SUFIXO);
    $("rotuloTexto").textContent = tipo === SUBSTITUIR ? "Localizar" : tipo === PREFIXO ? "Prefixo" : tipo === SUFIXO ? "Sufixo" : "Valor";
    $("dica").hidden = !(tipo === DEFINIR || tipo === PREFIXO || tipo === SUFIXO);
  }

  // ------------------------------------------------------------------ tabela

  function mostrarLinhas(r) {
    var corpo = $("grade");
    corpo.textContent = "";
    $("falhas").hidden = true;
    linhas = r.linhas.map(function (l) {
      var input = el("input", { type: "text", spellcheck: "false" });
      var linha = { id: l.id, atual: l.atual, novo: null, editado: false, input: input };
      input.addEventListener("input", function () {
        linha.novo = input.value;
        linha.editado = true;
        marcar(linha);
        contar();
      });
      linha.tr = el("tr", null,
        el("td", { classe: "meta", texto: l.id }),
        el("td", { texto: l.categoria }),
        el("td", { texto: l.familiaTipo }),
        el("td", { texto: String(l.quantidade) }),
        el("td", { classe: "atual", texto: l.atual }),
        el("td", { classe: "novo" }, input));
      corpo.appendChild(linha.tr);
      return linha;
    });
    var vazio = $("gradeVazia");
    vazio.className = "vazio";
    vazio.textContent = !$("parametro").value ? "Marque as categorias e escolha o parâmetro." : "Nenhum elemento passa no filtro.";
    vazio.hidden = linhas.length > 0;
    $("resumoFiltro").textContent = r.resumoFiltro || "";
    $("contLinhas").textContent = linhas.length ? "(" + linhas.length + ")" : "";
    mostrarNovos(r.novos);
  }

  /** Coloca a prévia na coluna Novo valor (descarta o que foi editado à mão, como na janela antiga). */
  function mostrarNovos(novos) {
    linhas.forEach(function (l, i) {
      l.novo = novos[i] === undefined ? null : novos[i];
      l.editado = false;
      l.input.value = l.novo === null ? "" : l.novo;
      marcar(l);
    });
    contar();
  }

  function muda(l) { return l.novo !== null && l.novo !== l.atual; }

  function marcar(l) { l.tr.classList.toggle("mudou", muda(l)); }

  function contar() {
    var n = linhas.filter(muda).length;
    if ($("parametro").value) $("status").textContent = n + " de " + linhas.length + " valor(es) vão mudar.";
    $("btnAplicar").disabled = ocupado || n === 0;
    $("btnSelecionar").disabled = ocupado || linhas.length === 0;
  }

  // ------------------------------------------------------------------ ações

  function ocupar(sim, texto) {
    ocupado = sim;
    $("btnAplicar").textContent = sim ? (texto || "Aguarde...") : "Aplicar no modelo";
    contar();
  }

  function montar() {
    chamar("montar", { texto: $("texto").value }).then(function (r) {
      if (!r) return;
      var tipo = inteiro("operacao");
      if (tipo === NUMERAR || tipo > SUFIXO) { $("operacao").value = String(DEFINIR); ajustarOperacao(); }
      $("texto").value = r.padrao;
      previa();
    }).catch(erro);
  }

  function selecionar() {
    chamar("selecionar").then(function (r) {
      $("status").textContent = r.quantidade + " elemento(s) selecionado(s) no Revit. A janela continua aberta.";
    }).catch(erro);
  }

  function aplicar() {
    if ($("btnAplicar").disabled) return;
    var editados = {};
    linhas.forEach(function (l) { if (l.editado) editados[l.id] = l.novo; });
    var resultado = "";
    ocupar(true, "Aplicando...");
    chamar("aplicar", { editados: editados, filtro: filtro(), operacao: operacao() })
      .then(function (r) {
        if (!r) return; // cancelou a confirmação
        mostrarLinhas(r);
        var texto = r.alterados + " valor(es) alterado(s)" + (r.totalFalhas > 0 ? ", " + r.totalFalhas + " falha(s)." : ".");
        if (r.totalFalhas > 0) {
          var caixa = $("falhas");
          caixa.textContent = "";
          caixa.appendChild(el("span", { texto: "Alguns valores não foram aceitos: " + r.falhas.join("; ") }));
          caixa.hidden = false;
        }
        S.aviso(texto, r.totalFalhas > 0);
        resultado = texto;
      })
      .catch(erro)
      .then(function () {
        ocupar(false);
        if (resultado) $("status").textContent = resultado;
      });
  }

  // ------------------------------------------------------------------ eventos

  document.querySelectorAll("#escopo .botao").forEach(function (b) {
    b.addEventListener("click", function () { if (b.dataset.escopo !== escopo) mudarEscopo(b.dataset.escopo); });
  });
  $("incluirTipo").addEventListener("change", mudarCategorias);
  $("parametro").addEventListener("change", escolherParametro);
  $("filtroModo").addEventListener("change", filtrar);
  var esperaFiltro = null;
  $("filtroTexto").addEventListener("input", function () { clearTimeout(esperaFiltro); esperaFiltro = setTimeout(filtrar, 150); });
  $("filtroMaiusculas").addEventListener("change", filtrar);
  $("operacao").addEventListener("change", function () { ajustarOperacao(); previa(); });
  ["texto", "substituto", "numPrefixo", "numInicio", "numPasso", "numDigitos"].forEach(function (id) {
    $(id).addEventListener("input", previa);
  });
  $("maiusculas").addEventListener("change", previa);
  $("btnMontar").addEventListener("click", montar);
  $("btnSelecionar").addEventListener("click", selecionar);
  $("btnFechar").addEventListener("click", function () { S.chamar("fechar").catch(function () { }); });
  $("btnAplicar").addEventListener("click", aplicar);
  document.addEventListener("keydown", function (e) { if (e.key === "Enter" && e.ctrlKey) aplicar(); });

  chamar("iniciar").then(function (r) {
    NUMERAR = r.operacoes.length - 1;
    if (r.familia) {
      // Editor de família: as linhas são os tipos da família; não há seleção nem vista.
      document.querySelectorAll("#escopo .botao").forEach(function (b) {
        if (b.dataset.escopo !== "Projeto") { b.hidden = true; return; }
        b.textContent = "Tipos da família";
        b.title = "Um valor por tipo da família (FamilyManager)";
        b.style.gridColumn = "1 / -1";
      });
      $("incluirTipo").parentNode.hidden = true;
      $("btnSelecionar").hidden = true;
    }
    preencherLista($("operacao"), r.operacoes);
    preencherLista($("filtroModo"), r.filtros);
    ajustarFiltro();
    ajustarOperacao();
    contar();
    mudarEscopo(r.escopo);
  }).catch(erro);
})();
