/*
  Preencher hierarquia (substitui a rotina Dynamo PREENCHER HIERARQUIA BIM).
  As quatro escolhas ficam na mesma janela e filtram umas às outras. Ao escolher o detalhe, o C# monta a prévia
  (valores e parâmetros da especificação); "Preencher família" cria o que falta e grava as fórmulas.
  Métodos do C# (PreencherHierarquiaJanela.cs): iniciar, recarregar, escolherPlanilha, previa, preencher.
*/
(function () {
  "use strict";
  var S = window.Syncro, el = S.el;
  var $ = function (id) { return document.getElementById(id); };

  var estado = null;      // o que o C# devolveu: família, planilha, itens, valores atuais
  var item = null;        // linha escolhida
  var previa = null;      // valores e parâmetros da linha escolhida
  var marcados = {};      // parâmetro -> verdadeiro/falso
  var ocupado = false;

  var CAMPOS = [
    { id: "ordem", chave: "Ordem", param: "CA_Ordem" },
    { id: "classif", chave: "Classificacao", param: "CA_Classificação" },
    { id: "espec", chave: "Especificacao", param: "CA_Especificação" },
    { id: "detalhe", chave: "Detalhe", param: "CA_Detalhe" },
  ];

  // ------------------------------------------------------------------ hierarquia (cascata)

  function unicos(lista) {
    var vistos = {}, saida = [];
    lista.forEach(function (v) { if (v && !vistos[v]) { vistos[v] = true; saida.push(v); } });
    return saida;
  }

  /** Itens que batem com as escolhas feitas até o nível k (exclusive). */
  function filtrar(ate) {
    var itens = estado ? estado.itens : [];
    for (var k = 0; k < ate; k++) {
      var v = $(CAMPOS[k].id).value;
      if (!v) return [];
      itens = itens.filter(function (i) { return i[CAMPOS[k].chave] === v; });
    }
    return itens;
  }

  /** Recalcula as listas a partir do nível k; escolhe sozinho quando só há uma opção. */
  function cascata(k, preferidos) {
    for (var n = k; n < CAMPOS.length; n++) {
      var sel = $(CAMPOS[n].id);
      var valores = unicos(filtrar(n).map(function (i) { return i[CAMPOS[n].chave]; }));
      S.opcoes(sel, valores, false);
      var quer = preferidos && preferidos[n];
      if (quer && valores.indexOf(quer) >= 0) sel.value = quer;
      else if (valores.length === 1) sel.value = valores[0];
      if (!sel.value) { for (var m = n + 1; m < CAMPOS.length; m++) S.opcoes($(CAMPOS[m].id), [], false); break; }
    }
    escolherItem();
  }

  function escolherItem() {
    var achados = filtrar(CAMPOS.length);
    item = achados.length ? achados[0] : null;
    mostrarFicha();
    if (!item) { previa = null; mostrarPrevia(); return; }
    S.chamar("previa", { item: item.Id }).then(function (p) {
      previa = p;
      marcados = {};
      p.parametros.forEach(function (x) { marcados[x.Nome] = true; });
      mostrarPrevia();
    }).catch(erro);
  }

  // ------------------------------------------------------------------ desenho

  function mostrarEstado(e) {
    estado = e;
    $("familia").textContent = e.familia ? e.familia.nome : "Nenhuma família aberta";
    $("categoria").textContent = e.familia && e.familia.categoria ? e.familia.categoria : "";
    var arquivo = (e.planilha || "").split(/[\\/]/).pop();
    $("planilha").textContent = arquivo ? "Planilha: " + arquivo : "Nenhuma planilha escolhida";
    $("planilha").title = e.planilha || "";

    var alerta = $("alerta");
    alerta.textContent = "";
    alerta.className = "alerta";
    if (!e.ehFamilia) {
      alerta.appendChild(el("span", { texto: "Abra a família no editor de famílias do Revit para preencher a hierarquia." }));
    } else if (e.erroPlanilha) {
      alerta.className = "alerta erro";
      alerta.appendChild(el("span", { texto: e.erroPlanilha }));
      alerta.appendChild(el("button", { classe: "botao", texto: "Escolher planilha", aoClick: trocarPlanilha }));
    } else if (e.avisos && e.avisos.length) {
      alerta.appendChild(el("span", { texto: e.avisos.join(" ") }));
    }
    alerta.hidden = !alerta.firstChild;

    // Pré-seleciona a hierarquia que a família já tem (ou mantém a escolha da tela).
    var preferidos = CAMPOS.map(function (c) {
      return $(c.id).value || (e.atual && e.atual[c.param]) || "";
    });
    S.opcoes($("ordem"), unicos(e.itens.map(function (i) { return i.Ordem; })), false);
    if (preferidos[0] && e.itens.some(function (i) { return i.Ordem === preferidos[0]; })) $("ordem").value = preferidos[0];
    cascata(1, preferidos);
    status();
  }

  function mostrarFicha() {
    var ficha = $("ficha");
    ficha.textContent = "";
    ficha.hidden = !item;
    if (!item) return;
    [["Código", item.Codigo], ["Tag", item.Tag], ["Unid.", item.Unidade], ["Dígito", item.Digito]].forEach(function (p) {
      ficha.appendChild(el("div", null, el("span", { classe: "chave", texto: p[0] }), el("span", { classe: "valor", texto: p[1] || "-" })));
    });
  }

  function mostrarPrevia(resultados) {
    var corpo = $("valores");
    corpo.textContent = "";
    var aviso = $("avisoPar");
    aviso.hidden = true;
    $("valoresVazio").hidden = !!previa;

    var porParametro = {};
    (resultados || []).forEach(function (r) { porParametro[r.Parametro] = r; });

    if (previa) {
      if (previa.controle) {
        aviso.textContent = "Insuflamento e exaustão ficam na mesma família: os valores que mudam entre os dois viram fórmula com o parâmetro " +
          previa.controle + " (marcado = exaustão).";
        aviso.hidden = false;
      }
      previa.valores.forEach(function (v) {
        var novo;
        if (v.ValorSeVerdadeiro !== null && v.ValorSeVerdadeiro !== undefined) {
          novo = el("div", { classe: "alternado" },
            el("span", null, el("span", { classe: "se", texto: "marcado: " }), v.ValorSeVerdadeiro || "-"),
            el("span", null, el("span", { classe: "se", texto: "desmarcado: " }), v.Valor || "-"));
        } else {
          novo = v.Valor ? v.Valor : el("span", { classe: "meta", texto: "sem valor (mantém o atual)" });
        }
        var atual = v.Atual === null || v.Atual === undefined ? null : v.Atual;
        var mudou = (v.Valor || v.ValorSeVerdadeiro) && atual !== v.Formatado;
        var r = porParametro[v.Parametro];
        // Instância/tipo pelo padrão do manual MEC; mostra a troca quando o parâmetro já existe de outro jeito.
        var vinculo = r && r.Vinculo ? r.Vinculo
          : (v.VinculoAtual && v.VinculoAtual !== v.Vinculo ? v.VinculoAtual + " → " + v.Vinculo : v.Vinculo);
        if (!r && v.VinculoAtual && v.VinculoAtual !== v.Vinculo) mudou = true;
        corpo.appendChild(el("tr", { classe: mudou ? "mudou" : "" },
          el("td", { classe: "nome", texto: v.Parametro }),
          el("td", { classe: "apagado", texto: vinculo || "" }),
          el("td", { classe: "apagado", texto: atual === null ? "não existe" : (atual || "-") }),
          el("td", { classe: "novo" }, novo),
          el("td", null, r ? el("span", { classe: "situacao " + (r.Ok ? "ok" : "erro"), texto: r.Situacao }) : null)));
      });
    }

    var lista = $("parametros");
    lista.textContent = "";
    var params = previa ? previa.parametros : [];
    if (!previa) {
      lista.appendChild(el("div", { classe: "vazio", texto: "Os parâmetros da especificação aparecem aqui." }));
    } else if (!params.length) {
      lista.appendChild(el("div", { classe: "vazio", texto: previa.semColuna
        ? "Esta especificação não tem coluna na aba de padronização de parâmetros: só a hierarquia será gravada."
        : "Nenhum parâmetro marcado para esta especificação na planilha." }));
    }
    params.forEach(function (p) {
      var r = porParametro[p.Nome];
      var caixa = el("input", { type: "checkbox", tabindex: "-1" });
      caixa.checked = !!marcados[p.Nome];
      caixa.disabled = !!p.Obrigatorio;
      var linha = el("div", { classe: "item" + (caixa.checked ? "" : " desligado"), title: p.Obrigatorio ? "Necessário para a fórmula de insuflamento/exaustão" : "" },
        caixa,
        el("span", { texto: p.Nome }),
        el("span", { classe: "lado" },
          r ? el("span", { classe: "etiqueta " + (r.Ok ? "ok" : "erro"), texto: r.Situacao })
            : p.Existe ? el("span", { classe: "etiqueta", texto: "já existe" }) : null,
          el("span", { classe: "tipo", texto: p.TipoDado || "" })));
      if (!p.Obrigatorio) {
        linha.addEventListener("click", function () {
          marcados[p.Nome] = !marcados[p.Nome];
          caixa.checked = marcados[p.Nome];
          linha.classList.toggle("desligado", !caixa.checked);
          status();
        });
      }
      lista.appendChild(linha);
    });
    $("btnTodos").disabled = $("btnNenhum").disabled = !params.length;
    status();
  }

  function selecionados() {
    return previa ? previa.parametros.filter(function (p) { return p.Obrigatorio || marcados[p.Nome]; }).map(function (p) { return p.Nome; }) : [];
  }

  function status() {
    var pode = !!(estado && estado.ehFamilia && item && previa && !ocupado);
    $("btnPreencher").disabled = !pode;
    var n = previa ? selecionados().length : 0;
    $("contParam").textContent = previa ? "(" + n + " de " + previa.parametros.length + ")" : "";
    $("status").textContent = !estado ? "" :
      !estado.ehFamilia ? "Disponível só no editor de famílias." :
      !item ? (estado.itens.length + " linhas na hierarquia") :
      previa ? previa.valores.length + " parâmetros da hierarquia e " + n + " da especificação" : "";
  }

  // ------------------------------------------------------------------ ações

  function erro(e) { S.aviso(e && e.message ? e.message : String(e), true); }

  function ocupar(sim, texto) {
    ocupado = sim;
    ["btnTrocar", "btnRecarregar"].forEach(function (id) { $(id).disabled = sim; });
    if (sim) { $("btnPreencher").textContent = texto || "Aguarde..."; $("btnPreencher").disabled = true; }
    else { $("btnPreencher").textContent = "Preencher família"; status(); }
  }

  function carregar(metodo) {
    ocupar(true, "Lendo...");
    return S.chamar(metodo).then(function (e) { if (e) mostrarEstado(e); }).catch(erro).then(function () { ocupar(false); });
  }

  function trocarPlanilha() { carregar("escolherPlanilha"); }

  function preencher() {
    if ($("btnPreencher").disabled) return;
    ocupar(true, "Preenchendo...");
    S.chamar("preencher", { item: item.Id, parametros: selecionados() })
      .then(function (r) {
        estado = r.estado;
        // Atualiza "Atual" com o que ficou gravado e mostra a situação de cada parâmetro.
        previa.valores.forEach(function (v) { v.Atual = estado.atual[v.Parametro] === undefined ? null : estado.atual[v.Parametro]; });
        previa.parametros.forEach(function (p) { p.Existe = estado.existentes.indexOf(p.Nome) >= 0; });
        mostrarPrevia(r.resultados);
        S.aviso(r.resumo, r.falhas > 0);
      })
      .catch(erro)
      .then(function () { ocupar(false); });
  }

  CAMPOS.forEach(function (c, k) {
    $(c.id).addEventListener("change", function () { cascata(k + 1); });
  });
  $("btnTrocar").addEventListener("click", trocarPlanilha);
  $("btnRecarregar").addEventListener("click", function () { carregar("recarregar"); });
  $("btnPreencher").addEventListener("click", preencher);
  $("btnTodos").addEventListener("click", function () { previa.parametros.forEach(function (p) { marcados[p.Nome] = true; }); mostrarPrevia(); });
  $("btnNenhum").addEventListener("click", function () { previa.parametros.forEach(function (p) { marcados[p.Nome] = !!p.Obrigatorio; }); mostrarPrevia(); });
  document.addEventListener("keydown", function (e) { if (e.key === "Enter" && e.ctrlKey) preencher(); });

  carregar("iniciar");
})();
