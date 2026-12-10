using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Syncro.Nucleo.Ferramentas;

namespace Syncro.Infra
{
    /// <summary>Uma ferramenta encontrada: o manifesto e a classe que a executa.</summary>
    public sealed class FerramentaRegistrada
    {
        /// <summary>Cria o registro.</summary>
        public FerramentaRegistrada(ManifestoFerramenta manifesto, Type classe)
        {
            Manifesto = manifesto;
            Classe = classe;
        }

        /// <summary>Manifesto da ferramenta.</summary>
        public ManifestoFerramenta Manifesto { get; }

        /// <summary>Classe que implementa o comando.</summary>
        public Type Classe { get; }
    }

    /// <summary>
    /// Encontra todas as ferramentas C# do Syncro: toda classe concreta que herda de
    /// <see cref="ComandoSyncro"/> entra na aba, sem precisar registrar em lugar nenhum.
    /// </summary>
    public static class CatalogoFerramentas
    {
        /// <summary>Procura as ferramentas na DLL do Syncro e valida os manifestos.</summary>
        /// <exception cref="System.InvalidOperationException">Manifesto inválido ou Id repetido.</exception>
        public static IList<FerramentaRegistrada> Descobrir()
        {
            var lista = new List<FerramentaRegistrada>();
            var tipos = Assembly.GetExecutingAssembly().GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && typeof(ComandoSyncro).IsAssignableFrom(t)
                            && !typeof(Rotinas.ComandoRotina).IsAssignableFrom(t)); // slots das rotinas Dynamo (decisão 0007)

            foreach (var tipo in tipos)
            {
                var comando = (ComandoSyncro)Activator.CreateInstance(tipo);
                var manifesto = comando.Manifesto;
                manifesto.Validar();
                lista.Add(new FerramentaRegistrada(manifesto, tipo));
            }

            var repetido = lista.GroupBy(f => f.Manifesto.Id).FirstOrDefault(g => g.Count() > 1);
            if (repetido != null)
                throw new InvalidOperationException($"Id de ferramenta repetido: {repetido.Key}");

            return lista;
        }
    }
}
