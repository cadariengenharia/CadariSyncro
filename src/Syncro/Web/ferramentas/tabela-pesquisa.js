/*
  Adicionar Lookup Table (substitui a rotina Dynamo ADD LOOKUP TABLE).
  Escolhe o CSV, mostra a prévia (tipos, chave, fórmulas size_lookup e a de CA_Alimentação) e aplica tudo numa
  transação só. Métodos do C# (TabelaPesquisaJanela.cs): iniciar, escolherCsv, recarregar, aplicar.
*/
(function () {
  "use strict";
  var S = window.Syncro, el = S.el;
  var $ = function (id) { return document.getElementById(id); };

  var familia = null, ehFamilia = false;
  var previa = null;
  var marcadas = {};        // parâmetro -> recebe fórmula
  var alimentacao = true;   // gravar CA_Alimentação quando a regra vale
  var resultados = null;    // última aplicação, por alvo:nome
  var ocupado = false;

  // ------------------------------------------------------------------ desenho

  function mostrarEstado(e, manterMarcas) {
    ehFamilia = e.ehFamilia;
    familia = e.familia;
    $("familia").textContent = familia ? familia.nome : "Nenhuma família aberta";
    $("categoria").textContent = familia ? [familia.categoria, familia.tipos + " tipo(s)"].filter(Boolean).join(" · ") : "";
    if (e.previa !== undefined) mostrarPrevia(e.previa, manterMarcas);
    alerta();
    status();
  }

  function alerta() {
    var a = $("alerta");
    a.textContent = "";
    a.className = "alerta";
    if (!ehFamilia) a.appendChild(el("span", { texto: "Abra a família no editor de famílias do Revit para adicionar a tabela." }));
    a.hidden = !a.firstChild;
  }

  function mostrarPrevia(p, manterMarcas) {
    previa = p;
    var tem = !!p;
    $("inicio").hidden = tem;
    $("resumoTabela").hidden = $("corpo").hidden = $("barraArquivo").hidden = !tem;
    if (!tem) return;

    $("arquivo").textContent = "CSV: " + (p.arquivo || "").split(/[\\/]/).pop();
    $("arquivo").title = p.arquivo || "";

    if (!manterMarcas) {
      marcadas = {};
      p.colunas.forEach(function (c) { if (c.Formula) marcadas[c.Nome] = true; });
      alimentacao = !!(p.alimentacao && p.alimentacao.Aplica && p.alimentacao.Existe);
    }

    var ficha = $("ficha");
    ficha.textContent = "";
    [["Nome no Revit", p.nome], ["Linhas", p.linhas], ["Colunas", p.colunas.length], ["Separador", p.separador], ["Chave da busca", p.chave.Nome]]
      .forEach(function (x) {
        ficha.appendChild(el("div", null, el("span", { classe: "chave", texto: x[0] }), el("span", { classe: "valor", texto: String(x[1]) })));
      });

    var avisos = [];
    if (p.substitui) avisos.push("A família já tem uma tabela chamada " + p.nome + ": ela será substituída por este arquivo.");
    if (!p.chave.Existe) avisos.push("O parâmetro chave " + p.chave.Nome + " não existe na família: crie-o antes (ou as fórmulas não vão funcionar).");
    else if (p.chave.TemFormula) avisos.push("O parâmetro chave " + p.chave.Nome + " tem fórmula: o valor não será gravado nos tipos.");
    $("avisoTabela").textContent = avisos.join(" ");
    $("avisoTabela").hidden = !avisos.length;

    $("rotuloChave").textContent = "Gravar " + p.chave.Nome + " em cada tipo";
    desenharColunas();
    desenharTipos();
    desenharAlimentacao();
  }

  function situacao(alvo, nome) {
    var r = resultados && resultados[alvo + ":" + nome];
    return r ? el("span", { classe: "situacao " + (r.Ok ? "ok" : "erro"), texto: r.Situacao }) : null;
  }

  function desenharColunas() {
    var corpo = $("colunas");
    corpo.textContent = "";
    var n = 0, total = 0;
    previa.colunas.forEach(function (c) {
      var caixa = el("input", { type: "checkbox" });
      var pode = !!c.Formula;
      caixa.checked = pode && !!marcadas[c.Nome];
      caixa.disabled = !pode;
      if (pode) { total++; if (caixa.checked) n++; }
      caixa.addEventListener("change", function () { marcadas[c.Nome] = caixa.checked; desenharColunas(); status(); });

      var formula = c.Chave ? el("span", { classe: "etiqueta", texto: "chave da busca" })
        : !c.Existe ? el("span", { classe: "meta", texto: "não existe na família" })
        : el("div", { classe: "formula", texto: c.Formula, title: c.FormulaAtual ? "Fórmula atual: " + c.FormulaAtual : "" });

      corpo.appendChild(el("tr", { classe: pode && !caixa.checked ? "desligada" : "" },
        el("td", null, caixa),
        el("td", { classe: "nome", texto: c.Nome, title: c.Nome }),
        el("td", { texto: c.Tipo + (c.Existe ? (c.Instancia ? " · inst." : " · tipo") : ""),
          title: (c.Unidade ? "Unidade: " + c.Unidade + ". " : "") + (c.Existe ? (c.Instancia ? "Parâmetro de instância" : "Parâmetro de tipo") : "") }),
        el("td", null, formula),
        el("td", null, situacao("parametro", c.Nome))));
    });
    $("contFormulas").textContent = "(" + n + " de " + total + ")";
    $("btnTodas").disabled = $("btnNenhuma").disabled = total === 0;
  }

  function desenharTipos() {
    var lista = $("tipos");
    lista.textContent = "";
    var novos = 0;
    previa.tipos.forEach(function (t) {
      if (!t.Existe) novos++;
      var r = situacao("tipo", t.Nome);
      lista.appendChild(el("div", { classe: "item", style: "cursor:default" },
        el("span", { classe: "nome", texto: t.Nome }),
        el("span", { classe: "lado" },
          r || el("span", { classe: "etiqueta", texto: t.Existe ? "já existe" : "novo" }),
          el("span", { classe: "tipo", texto: previa.chave.Nome + " = " + (t.ValorChave || "-") + (t.Linhas > 1 ? " · " + t.Linhas + " linhas" : "") }))));
    });
    if (!previa.tipos.length) lista.appendChild(el("div", { classe: "vazio", texto: "A primeira coluna do CSV está vazia: nenhum tipo para criar." }));
    $("contTipos").textContent = "(" + previa.tipos.length + ", " + novos + " novo(s))";
  }

  function desenharAlimentacao() {
    var caixa = $("alimentacao");
    caixa.textContent = "";
    var a = previa.alimentacao;
    caixa.hidden = !a;
    if (!a) return;

    caixa.appendChild(el("h2", { classe: "topico", texto: "Alimentação elétrica" }));
    if (!a.Aplica) {
      caixa.appendChild(el("div", { classe: "meta", texto: "CA_Alimentação não será gravado: " + a.Motivo }));
      return;
    }
    var marca = el("input", { type: "checkbox" });
    marca.checked = alimentacao && a.Existe;
    marca.disabled = !a.Existe;
    marca.addEventListener("change", function () { alimentacao = marca.checked; status(); });
    caixa.appendChild(el("label", { classe: "opcao" }, marca,
      el("span", { texto: a.Existe ? "Gravar a fórmula em CA_Alimentação (" + a.Resumo + ")" : "CA_Alimentação não existe na família" }),
      situacao("parametro", "CA_Alimentação")));
    if (a.Motivo) caixa.appendChild(el("div", { classe: "meta", texto: a.Motivo }));
    caixa.appendChild(el("div", { classe: "formula", texto: a.Formula }));
  }

  function status() {
    var pode = ehFamilia && !!previa && !ocupado;
    $("btnAplicar").disabled = !pode;
    if (!previa) { $("status").textContent = ehFamilia ? "Escolha o CSV para ver a prévia." : ""; return; }
    var formulas = Object.keys(marcadas).filter(function (k) { return marcadas[k]; }).length;
    var novos = $("optTipos").checked ? previa.tipos.filter(function (t) { return !t.Existe; }).length : 0;
    $("status").textContent = "Tabela " + previa.nome + ", " + novos + " tipo(s) novo(s), " + formulas + " fórmula(s)" +
      (alimentacao && previa.alimentacao && previa.alimentacao.Aplica ? " e CA_Alimentação" : "");
  }

  // ------------------------------------------------------------------ ações

  function erro(e) { S.aviso(e && e.message ? e.message : String(e), true); }

  function ocupar(sim, texto) {
    ocupado = sim;
    ["btnTrocar", "btnRecarregar", "btnEscolher"].forEach(function (id) { $(id).disabled = sim; });
    $("btnAplicar").textContent = sim ? (texto || "Aguarde...") : "Adicionar à família";
    if (sim) $("btnAplicar").disabled = true; else status();
  }

  function escolher() {
    ocupar(true, "Lendo...");
    S.chamar("escolherCsv")
      .then(function (r) { if (r) { resultados = null; mostrarPrevia(r.previa, false); } })
      .catch(erro)
      .then(function () { ocupar(false); });
  }

  function recarregar() {
    ocupar(true, "Lendo...");
    S.chamar("recarregar")
      .then(function (e) { resultados = null; mostrarEstado(e, true); })
      .catch(erro)
      .then(function () { ocupar(false); });
  }

  function aplicar() {
    if ($("btnAplicar").disabled) return;
    ocupar(true, "Adicionando...");
    S.chamar("aplicar", {
      criarTipos: $("optTipos").checked,
      preencherChave: $("optChave").checked,
      formulas: Object.keys(marcadas).filter(function (k) { return marcadas[k]; }),
      alimentacao: alimentacao,
    })
      .then(function (r) {
        resultados = {};
        r.resultados.forEach(function (x) { resultados[x.Alvo + ":" + x.Nome] = x; });
        mostrarEstado(r, true);
        S.aviso(r.resumo, r.falhas > 0);
      })
      .catch(erro)
      .then(function () { ocupar(false); });
  }

  $("btnEscolher").addEventListener("click", escolher);
  $("btnTrocar").addEventListener("click", escolher);
  $("btnRecarregar").addEventListener("click", recarregar);
  $("btnAplicar").addEventListener("click", aplicar);
  $("optTipos").addEventListener("change", status);
  $("btnTodas").addEventListener("click", function () { previa.colunas.forEach(function (c) { if (c.Formula) marcadas[c.Nome] = true; }); desenharColunas(); status(); });
  $("btnNenhuma").addEventListener("click", function () { marcadas = {}; desenharColunas(); status(); });
  document.addEventListener("keydown", function (e) { if (e.key === "Enter" && e.ctrlKey) aplicar(); });

  ocupar(true, "Lendo...");
  S.chamar("iniciar").then(function (e) { mostrarEstado(e, false); }).catch(erro).then(function () { ocupar(false); });
})();
