using System.Collections.ObjectModel;

namespace Vitral.Ui.Barra;

internal static class Listas
{
    /// Deixa a lista igual a <paramref name="novos"/> trocando só o que mudou: quem não mudou fica com o mouse e o foco.
    public static void Igualar<T>(this ObservableCollection<T> lista, IReadOnlyList<T> novos)
    {
        for (int i = 0; i < novos.Count; i++)
        {
            if (i >= lista.Count) lista.Add(novos[i]);
            else if (!EqualityComparer<T>.Default.Equals(lista[i], novos[i])) lista[i] = novos[i];
        }
        while (lista.Count > novos.Count) lista.RemoveAt(lista.Count - 1);
    }
}
