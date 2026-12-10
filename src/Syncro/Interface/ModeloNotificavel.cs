using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace Syncro.Interface
{
    /// <summary>Base simples de notificação de mudança para as telas WPF.</summary>
    public abstract class ModeloNotificavel : INotifyPropertyChanged
    {
        /// <inheritdoc />
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>Atualiza o campo e avisa a tela.</summary>
        protected bool Definir<T>(ref T campo, T valor, [CallerMemberName] string nome = null)
        {
            if (EqualityComparer<T>.Default.Equals(campo, valor)) return false;
            campo = valor;
            Avisar(nome);
            return true;
        }

        /// <summary>Avisa a tela que uma propriedade mudou.</summary>
        protected void Avisar([CallerMemberName] string nome = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nome));
    }

    /// <summary>Item com caixa de seleção e um texto (listas de categorias, projetos, parâmetros...).</summary>
    public sealed class ItemMarcavel<T> : ModeloNotificavel
    {
        private bool _marcado;

        /// <summary>Cria o item.</summary>
        public ItemMarcavel(T valor, string texto, bool marcado = false, string detalhe = null)
        {
            Valor = valor;
            Texto = texto;
            Detalhe = detalhe;
            _marcado = marcado;
        }

        /// <summary>Objeto representado.</summary>
        public T Valor { get; }

        /// <summary>Texto mostrado.</summary>
        public string Texto { get; }

        /// <summary>Texto secundário (opcional).</summary>
        public string Detalhe { get; }

        /// <summary>Marcado.</summary>
        public bool Marcado { get => _marcado; set => Definir(ref _marcado, value); }

        /// <inheritdoc />
        public override string ToString() => Texto;
    }

    /// <summary>Comando simples para botões ligados ao modelo.</summary>
    public sealed class Acao : ICommand
    {
        private readonly Action _executar;

        /// <summary>Cria o comando.</summary>
        public Acao(Action executar) { _executar = executar; }

        /// <inheritdoc />
        public event EventHandler CanExecuteChanged { add { } remove { } }

        /// <inheritdoc />
        public bool CanExecute(object parameter) => true;

        /// <inheritdoc />
        public void Execute(object parameter) => _executar();
    }
}
