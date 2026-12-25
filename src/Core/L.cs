using System;
using System.Collections.Generic;

namespace Intercolonial.Core
{
    /// <summary>
    /// Textos do mod. O português é a própria chave: quem lê o código lê o que aparece na tela.
    /// Quem joga em outro idioma lê em inglês.
    /// </summary>
    public static class L
    {
        /// <summary>O jogo está em português? O idioma só é conhecido depois que os mods carregam, então pergunto na hora.</summary>
        public static Func<bool> Portuguese = () => true;

        public static string T(string pt)
        {
            return !Portuguese() && English.Table.TryGetValue(pt, out var t) ? t : pt;
        }

        /// <param name="a">O que entra no lugar de {0}, {1}...</param>
        public static string T(string pt, params object[] a) => string.Format(System.Globalization.CultureInfo.InvariantCulture, T(pt), a);
    }
}
