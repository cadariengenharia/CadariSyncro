using System;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;

namespace Syncro.Revit
{
    /// <summary>
    /// Transação do Syncro: igual à Transaction do Revit, mas descarta os avisos (warnings) durante
    /// operações em lote, para não abrir uma caixa a cada elemento. Erros continuam com o tratamento padrão
    /// do Revit. Uso: <c>using (var t = new TransacaoSyncro(doc, "Syncro: ...")) { t.Start(); ...; t.Commit(); }</c>
    /// </summary>
    public sealed class TransacaoSyncro : IDisposable
    {
        private readonly Transaction _t;
        private readonly SupressorAvisos _supressor = new SupressorAvisos();

        /// <summary>Cria a transação com o nome que aparece no Desfazer.</summary>
        public TransacaoSyncro(Document doc, string nome)
        {
            _t = new Transaction(doc, nome);
        }

        /// <summary>Avisos descartados nesta transação.</summary>
        public int AvisosSuprimidos => _supressor.Quantidade;

        /// <summary>A transação foi iniciada e ainda não foi confirmada nem desfeita.</summary>
        public bool Aberta => _t.HasStarted() && !_t.HasEnded();

        /// <summary>Inicia e liga o descarte de avisos.</summary>
        public TransactionStatus Start()
        {
            var status = _t.Start();
            var opcoes = _t.GetFailureHandlingOptions();
            opcoes.SetFailuresPreprocessor(_supressor);
            _t.SetFailureHandlingOptions(opcoes);
            return status;
        }

        /// <summary>Confirma.</summary>
        public TransactionStatus Commit() => _t.Commit();

        /// <summary>Desfaz.</summary>
        public TransactionStatus RollBack() => _t.RollBack();

        /// <inheritdoc />
        public void Dispose() => _t.Dispose();
    }

    /// <summary>Descarta avisos (warnings) de uma transação. Erros seguem o tratamento padrão do Revit.</summary>
    public sealed class SupressorAvisos : IFailuresPreprocessor
    {
        /// <summary>Avisos descartados.</summary>
        public int Quantidade { get; private set; }

        /// <inheritdoc />
        public FailureProcessingResult PreprocessFailures(FailuresAccessor falhas)
        {
            foreach (var f in falhas.GetFailureMessages())
            {
                if (f.GetSeverity() != FailureSeverity.Warning) continue;
                falhas.DeleteWarning(f);
                Quantidade++;
            }
            return FailureProcessingResult.Continue;
        }
    }

    /// <summary>
    /// Grupo de transações do Syncro: uma <see cref="TransacaoSyncro"/> por item, dentro de um
    /// <c>TransactionGroup</c>. Se um item falha, só ele é desfeito; os outros continuam.
    /// No fim, <see cref="Assimilar"/> junta tudo num único Desfazer com o nome do grupo.
    /// Se o grupo for descartado sem assimilar (exceção ou cancelamento), tudo é desfeito.
    /// <code>
    /// using (var g = new GrupoTransacaoSyncro(doc, "Syncro: Criar parâmetros"))
    /// {
    ///     foreach (var item in itens)
    ///         if (!g.Item("Criar " + item.Nome, () => Criar(item), out var erro)) item.Situacao = "Erro: " + erro;
    ///     g.Assimilar();
    /// }
    /// </code>
    /// </summary>
    public sealed class GrupoTransacaoSyncro : IDisposable
    {
        private readonly Document _doc;
        private readonly TransactionGroup _grupo;

        /// <summary>Abre o grupo (o documento não pode ter transação aberta).</summary>
        public GrupoTransacaoSyncro(Document doc, string nome)
        {
            _doc = doc;
            _grupo = new TransactionGroup(doc, nome);
            _grupo.Start();
        }

        /// <summary>Itens confirmados.</summary>
        public int Confirmados { get; private set; }

        /// <summary>Itens desfeitos por erro.</summary>
        public int Desfeitos { get; private set; }

        /// <summary>Avisos do Revit descartados nos itens.</summary>
        public int AvisosSuprimidos { get; private set; }

        /// <summary>
        /// Executa um item na sua própria transação. Exceção (ou retorno falso de <paramref name="acao"/>)
        /// desfaz só esse item. Devolve verdadeiro se o item foi confirmado.
        /// </summary>
        public bool Item(string nome, Func<bool> acao, out string erro)
        {
            erro = null;
            using (var t = new TransacaoSyncro(_doc, nome))
            {
                try
                {
                    t.Start();
                    if (!acao())
                    {
                        if (t.Aberta) t.RollBack();
                        Desfeitos++;
                        return false;
                    }
                    var status = t.Commit();
                    AvisosSuprimidos += t.AvisosSuprimidos;
                    if (status != TransactionStatus.Committed)
                    {
                        erro = "o Revit não aceitou a alteração";
                        Desfeitos++;
                        return false;
                    }
                    Confirmados++;
                    return true;
                }
                catch (Autodesk.Revit.Exceptions.OperationCanceledException)
                {
                    if (t.Aberta) t.RollBack();
                    throw;
                }
                catch (Exception ex)
                {
                    if (t.Aberta) t.RollBack();
                    erro = ex.Message;
                    Desfeitos++;
                    return false;
                }
            }
        }

        /// <summary>Executa um item que não tem como "recusar" (só exceção desfaz).</summary>
        public bool Item(string nome, Action acao, out string erro) => Item(nome, () => { acao(); return true; }, out erro);

        /// <summary>Junta as transações num único Desfazer. Se nada foi confirmado, desfaz o grupo.</summary>
        public void Assimilar()
        {
            if (!_grupo.HasStarted() || _grupo.HasEnded()) return;
            if (Confirmados == 0) _grupo.RollBack();
            else _grupo.Assimilate();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            try
            {
                if (_grupo.HasStarted() && !_grupo.HasEnded()) _grupo.RollBack();
            }
            finally
            {
                _grupo.Dispose();
            }
        }
    }

    /// <summary>
    /// Descarta avisos de qualquer transação do Revit enquanto estiver ativo, inclusive as que o próprio
    /// Revit abre (por exemplo, ao recarregar uma família no projeto). Usar só durante o lote:
    /// <c>using (new SupressaoAvisosAplicacao(app)) { ... }</c>.
    /// </summary>
    public sealed class SupressaoAvisosAplicacao : IDisposable
    {
        private readonly Autodesk.Revit.ApplicationServices.Application _app;

        /// <summary>Liga a supressão.</summary>
        public SupressaoAvisosAplicacao(Autodesk.Revit.ApplicationServices.Application app)
        {
            _app = app;
            _app.FailuresProcessing += AoProcessarFalhas;
        }

        /// <summary>Avisos descartados.</summary>
        public int Quantidade { get; private set; }

        private void AoProcessarFalhas(object sender, FailuresProcessingEventArgs e)
        {
            var falhas = e.GetFailuresAccessor();
            var apagou = false;
            foreach (var f in falhas.GetFailureMessages())
            {
                if (f.GetSeverity() != FailureSeverity.Warning) continue;
                falhas.DeleteWarning(f);
                Quantidade++;
                apagou = true;
            }
            if (apagou) e.SetProcessingResult(FailureProcessingResult.Continue);
        }

        /// <inheritdoc />
        public void Dispose() => _app.FailuresProcessing -= AoProcessarFalhas;
    }
}
