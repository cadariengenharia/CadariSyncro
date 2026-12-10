using System;
using System.Collections.Generic;
using System.Linq;

namespace Syncro.Revit
{
    /// <summary>De onde vem o parâmetro.</summary>
    public enum OrigemParametro
    {
        /// <summary>Compartilhado (tem GUID, vem de um arquivo de compartilhados).</summary>
        Compartilhado,
        /// <summary>Parâmetro só da família.</summary>
        Familia,
        /// <summary>Parâmetro de projeto não compartilhado (só leitura de origem: a API não cria).</summary>
        Projeto,
        /// <summary>Parâmetro interno do Revit (incorporado).</summary>
        Incorporado,
    }

    /// <summary>Situação da linha na grade (o que acontece ao Aplicar).</summary>
    public enum EstadoParametro
    {
        /// <summary>Já existe e não mudou.</summary>
        Existente,
        /// <summary>Será criado.</summary>
        Novo,
        /// <summary>Já existe e será alterado.</summary>
        Modificado,
        /// <summary>Será apagado.</summary>
        Apagar,
    }

    /// <summary>
    /// Uma linha da grade do Gerenciar parâmetros: um parâmetro do projeto ou da família (existente ou novo),
    /// com as edições pendentes. Nada vai para o modelo até Aplicar. Grupo e tipo de dado ficam como texto
    /// (identificador do ForgeTypeId) e só viram tipo da API na gravação.
    /// </summary>
    public sealed class LinhaParametro : Interface.ModeloNotificavel
    {
        /// <summary>Rótulos das origens, na ordem do enum.</summary>
        public static readonly string[] RotulosOrigem = { "Parâmetro compartilhado", "Parâmetro da família", "Parâmetro de projeto", "Incorporado" };

        /// <summary>Rótulos de instância/tipo.</summary>
        public static readonly string[] RotulosVinculo = { "Instância", "Tipo" };

        private bool _marcado;
        private string _nome = "";
        private OrigemParametro _origem;
        private string _disciplina;
        private string _tipoDado;
        private string _grupo;
        private bool _instancia = true;
        private string _valor = "";
        private string _formula = "";
        private string _categorias = "";
        private bool _variarEntreGrupos;
        private bool _apagar;
        private string _situacao = "";

        // Valores lidos do modelo (para saber se a linha mudou).
        private string _nomeOriginal, _grupoOriginal, _valorOriginal, _formulaOriginal, _categoriasOriginal;
        private bool _instanciaOriginal, _variarOriginal;

        /// <summary>Documento é família.</summary>
        public bool EmFamilia { get; set; }

        /// <summary>Linha nova (ainda não existe no modelo).</summary>
        public bool Novo { get; set; }

        /// <summary>Somente leitura no Revit (valor não pode ser editado).</summary>
        public bool SomenteLeitura { get; set; }

        /// <summary>Parâmetro de relatório (valor vem da geometria).</summary>
        public bool Relatorio { get; set; }

        /// <summary>GUID (compartilhado).</summary>
        public string Guid { get; set; } = "";

        /// <summary>Grupo dentro do arquivo de compartilhados (linhas importadas do arquivo).</summary>
        public string GrupoArquivo { get; set; } = "";

        /// <summary>Id no modelo: ParameterElement (projeto) ou FamilyParameter (família). 0 = novo.</summary>
        public long IdElemento { get; set; }

        /// <summary>Projeto: UniqueId do ParameterElement (liga a linha do Excel ao parâmetro).</summary>
        public string UniqueId { get; set; } = "";

        /// <summary>Identificador do tipo de dado (ForgeTypeId.TypeId).</summary>
        public string IdTipoDado { get; set; } = "";

        /// <summary>Linha marcada na caixa da esquerda.</summary>
        public bool Marcado { get => _marcado; set => Definir(ref _marcado, value); }

        /// <summary>Nome (o novo, se foi editado).</summary>
        public string Nome { get => _nome; set { if (Definir(ref _nome, (value ?? "").Trim())) Mudou(); } }

        /// <summary>Nome lido do modelo.</summary>
        public string NomeOriginal => _nomeOriginal ?? _nome;

        /// <summary>Origem.</summary>
        public OrigemParametro Origem
        {
            get => _origem;
            set { if (Definir(ref _origem, value)) { Avisar(nameof(OrigemTexto)); Avisar(nameof(PodeEditarNome)); Mudou(); } }
        }

        /// <summary>Origem como texto (lista da grade).</summary>
        public string OrigemTexto
        {
            get => RotulosOrigem[(int)_origem];
            set { var i = Array.IndexOf(RotulosOrigem, value); if (i >= 0) Origem = (OrigemParametro)i; }
        }

        /// <summary>Opções de origem para a lista desta linha.</summary>
        public IList<string> OpcoesOrigem => !Novo ? new[] { OrigemTexto }
            : EmFamilia ? new[] { RotulosOrigem[0], RotulosOrigem[1] } : new[] { RotulosOrigem[0] };

        /// <summary>Disciplina do tipo de dado.</summary>
        public string Disciplina
        {
            get => _disciplina;
            set
            {
                if (!Definir(ref _disciplina, value)) return;
                Avisar(nameof(OpcoesTipo));
                var tipos = CatalogoParametros.Tipos(value);
                if (!tipos.Contains(_tipoDado)) TipoDado = tipos.FirstOrDefault();
            }
        }

        /// <summary>Tipo de dado (rótulo).</summary>
        public string TipoDado
        {
            get => _tipoDado;
            set
            {
                if (!Definir(ref _tipoDado, value)) return;
                var t = CatalogoParametros.TipoPorRotulo(_disciplina, value);
                if (t != null) IdTipoDado = t.Id;
            }
        }

        /// <summary>Tipos de dado da disciplina escolhida.</summary>
        public IList<string> OpcoesTipo => Novo ? CatalogoParametros.Tipos(_disciplina) : new[] { _tipoDado };

        /// <summary>Disciplinas (para a lista).</summary>
        public IList<string> OpcoesDisciplina => Novo ? CatalogoParametros.Disciplinas : new[] { _disciplina };

        /// <summary>Agrupar sob (rótulo do grupo).</summary>
        public string Grupo { get => _grupo; set { if (Definir(ref _grupo, value)) Mudou(); } }

        /// <summary>Instância (verdadeiro) ou Tipo.</summary>
        public bool Instancia
        {
            get => _instancia;
            set { if (Definir(ref _instancia, value)) { Avisar(nameof(VinculoTexto)); Avisar(nameof(PodeVariar)); Mudou(); } }
        }

        /// <summary>Instância/Tipo como texto.</summary>
        public string VinculoTexto
        {
            get => _instancia ? RotulosVinculo[0] : RotulosVinculo[1];
            set => Instancia = value != RotulosVinculo[1];
        }

        /// <summary>Família: valor (no tipo atual ao ler; gravado em todos os tipos ao aplicar).</summary>
        public string Valor { get => _valor; set { if (Definir(ref _valor, value ?? "")) Mudou(); } }

        /// <summary>Família: fórmula (sem o "=").</summary>
        public string Formula
        {
            get => _formula;
            set
            {
                var f = (value ?? "").Trim();
                if (f.StartsWith("=", StringComparison.Ordinal)) f = f.Substring(1).Trim();
                if (Definir(ref _formula, f)) { Avisar(nameof(PodeEditarValor)); Mudou(); }
            }
        }

        /// <summary>Projeto: categorias, separadas por "; ".</summary>
        public string Categorias { get => _categorias; set { if (Definir(ref _categorias, value ?? "")) Mudou(); } }

        /// <summary>Projeto, instância: valores podem variar por instância de grupo.</summary>
        public bool VariarEntreGrupos { get => _variarEntreGrupos; set { if (Definir(ref _variarEntreGrupos, value)) Mudou(); } }

        /// <summary>Marcada para apagar ao Aplicar.</summary>
        public bool Apagar { get => _apagar; set { if (Definir(ref _apagar, value)) Mudou(); } }

        /// <summary>Resultado da última aplicação ou aviso.</summary>
        public string Situacao { get => _situacao; set => Definir(ref _situacao, value ?? ""); }

        // ------------------------------------------------------------------ estado e permissões

        /// <summary>Interno do Revit.</summary>
        public bool Interno => _origem == OrigemParametro.Incorporado;

        /// <summary>Situação da linha.</summary>
        public EstadoParametro Estado =>
            _apagar ? EstadoParametro.Apagar : Novo ? EstadoParametro.Novo : Modificado ? EstadoParametro.Modificado : EstadoParametro.Existente;

        /// <summary>Símbolo da coluna de estado.</summary>
        public string Simbolo => Estado == EstadoParametro.Novo ? "+" : Estado == EstadoParametro.Modificado ? "✎" : Estado == EstadoParametro.Apagar ? "✕" : "✓";

        /// <summary>Existe e algum campo editável mudou.</summary>
        public bool Modificado => !Novo && (
            _nome != _nomeOriginal || _grupo != _grupoOriginal || _instancia != _instanciaOriginal
            || (EmFamilia && (_formula != _formulaOriginal || (_formula.Length == 0 && _valor != _valorOriginal)))
            || (!EmFamilia && (_categorias != _categoriasOriginal || (_instancia && _variarEntreGrupos != _variarOriginal))));

        /// <summary>Nome editável: linha nova, ou parâmetro da família (compartilhado tem o nome do arquivo).</summary>
        public bool PodeEditarNome => Novo || (EmFamilia && _origem == OrigemParametro.Familia);

        /// <summary>Origem, disciplina e tipo de dado: só em linha nova (o Revit não troca o tipo de dado).</summary>
        public bool PodeEditarDefinicao => Novo;

        /// <summary>Grupo e instância/tipo: tudo menos incorporado.</summary>
        public bool PodeEditarVinculo => !Interno;

        /// <summary>Valor: família, sem fórmula, editável e não de relatório.</summary>
        public bool PodeEditarValor => EmFamilia && !SomenteLeitura && !Relatorio && _formula.Length == 0;

        /// <summary>Fórmula: família, não incorporado e não de relatório.</summary>
        public bool PodeEditarFormula => EmFamilia && !Interno && !Relatorio;

        /// <summary>Variar entre grupos: projeto, instância.</summary>
        public bool PodeVariar => !EmFamilia && _instancia && !Interno;

        /// <summary>Pode ser apagado (interno do Revit não).</summary>
        public bool PodeApagar => !Interno;

        /// <summary>Guarda os valores atuais como "lidos do modelo" (depois de ler ou aplicar).</summary>
        public void FixarOriginal()
        {
            _nomeOriginal = _nome;
            _grupoOriginal = _grupo;
            _instanciaOriginal = _instancia;
            _valorOriginal = _valor;
            _formulaOriginal = _formula;
            _categoriasOriginal = _categorias;
            _variarOriginal = _variarEntreGrupos;
            Mudou();
        }

        /// <summary>Volta os campos editados aos valores lidos do modelo.</summary>
        public void Descartar()
        {
            if (Novo) return;
            Nome = _nomeOriginal;
            Grupo = _grupoOriginal;
            Instancia = _instanciaOriginal;
            Formula = _formulaOriginal;
            Valor = _valorOriginal;
            Categorias = _categoriasOriginal;
            VariarEntreGrupos = _variarOriginal;
            Apagar = false;
        }

        /// <summary>O que mudou, para o resumo (nome, grupo, vínculo...).</summary>
        public bool NomeMudou => !Novo && _nome != _nomeOriginal;

        /// <summary>Grupo mudou.</summary>
        public bool GrupoMudou => !Novo && _grupo != _grupoOriginal;

        /// <summary>Instância/tipo mudou.</summary>
        public bool VinculoMudou => !Novo && _instancia != _instanciaOriginal;

        /// <summary>Fórmula mudou.</summary>
        public bool FormulaMudou => !Novo && _formula != _formulaOriginal;

        /// <summary>Valor mudou (e não há fórmula).</summary>
        public bool ValorMudou => !Novo && _formula.Length == 0 && _valor != _valorOriginal;

        /// <summary>Categorias mudaram.</summary>
        public bool CategoriasMudaram => !Novo && _categorias != _categoriasOriginal;

        /// <summary>Variação entre grupos mudou.</summary>
        public bool VariacaoMudou => !Novo && _variarEntreGrupos != _variarOriginal;

        private void Mudou()
        {
            Avisar(nameof(Estado));
            Avisar(nameof(Simbolo));
            Avisar(nameof(Modificado));
        }

        /// <summary>Cópia como linha nova (Duplicar). A cópia nunca é compartilhada em família.</summary>
        public LinhaParametro Duplicar(string nomeNovo) => new LinhaParametro
        {
            EmFamilia = EmFamilia,
            Novo = true,
            _nome = nomeNovo,
            _origem = EmFamilia ? OrigemParametro.Familia : OrigemParametro.Compartilhado,
            _disciplina = _disciplina,
            _tipoDado = _tipoDado,
            IdTipoDado = IdTipoDado,
            _grupo = _grupo,
            _instancia = _instancia,
            _valor = _formula.Length == 0 ? _valor : "",
            _formula = _formula,
            _categorias = _categorias,
            _variarEntreGrupos = _variarEntreGrupos,
            Situacao = "Cópia de " + _nome,
        };

        /// <summary>Notifica a tela que as listas desta linha mudaram (depois de virar nova, por exemplo).</summary>
        public void AtualizarListas()
        {
            Avisar(nameof(OpcoesOrigem));
            Avisar(nameof(OpcoesDisciplina));
            Avisar(nameof(OpcoesTipo));
            Avisar(nameof(PodeEditarNome));
            Avisar(nameof(PodeEditarDefinicao));
        }
    }
}
