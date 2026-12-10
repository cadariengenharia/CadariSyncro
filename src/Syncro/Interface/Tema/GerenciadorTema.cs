using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Syncro.Infra;

namespace Syncro.Interface.Tema
{
    /// <summary>
    /// Tema atual do Syncro. Trocar o tema atualiza todas as janelas abertas e salva a escolha
    /// por pessoa (config.json), como pede o manual (seção 2.5).
    /// </summary>
    public static class GerenciadorTema
    {
        private static readonly List<WeakReference<FrameworkElement>> Elementos = new List<WeakReference<FrameworkElement>>();
        private static TemaSyncro? _atual;

        /// <summary>Tema em uso.</summary>
        public static TemaSyncro Atual
        {
            get
            {
                if (_atual == null) _atual = Paleta.Ler(Contexto.Configuracao.Tema);
                return _atual.Value;
            }
        }

        /// <summary>Avisado quando o tema muda.</summary>
        public static event Action<TemaSyncro> Mudou;

        /// <summary>Aplica estilos e cores a uma janela (ou controle raiz) e passa a acompanhar as trocas.</summary>
        public static void Registrar(FrameworkElement elemento)
        {
            elemento.Resources.MergedDictionaries.Add(new Estilos());
            elemento.Resources.MergedDictionaries.Add(Paleta.Criar(Atual));
            lock (Elementos) Elementos.Add(new WeakReference<FrameworkElement>(elemento));
        }

        /// <summary>Troca o tema de todas as janelas abertas e salva a escolha.</summary>
        public static void Aplicar(TemaSyncro tema)
        {
            _atual = tema;
            Contexto.Configuracao.Tema = tema.ToString();
            try { Contexto.Configuracao.Salvar(); } catch { /* preferência */ }

            List<FrameworkElement> vivos;
            lock (Elementos)
            {
                Elementos.RemoveAll(w => !w.TryGetTarget(out _));
                vivos = Elementos.Select(w => w.TryGetTarget(out var e) ? e : null).Where(e => e != null).ToList();
            }

            foreach (var e in vivos)
            {
                if (!e.Dispatcher.CheckAccess()) continue; // janelas de outra thread (carregamento) seguem o tema na próxima abertura
                var dics = e.Resources.MergedDictionaries;
                var antigo = dics.FirstOrDefault(x => x.Contains("NomeTema"));
                if (antigo != null) dics.Remove(antigo);
                dics.Add(Paleta.Criar(tema));
            }
            Mudou?.Invoke(tema);
        }
    }
}
