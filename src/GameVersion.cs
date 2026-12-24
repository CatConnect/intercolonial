using System;
using HarmonyLib;

namespace Intercolonial
{
    /// <summary>O que muda entre as versões do jogo em que o mesmo arquivo do mod funciona.</summary>
    static class GameVersion
    {
        // Só existe da U60 em diante. Na U59 não há momento em que salvar seja proibido.
        static readonly System.Reflection.MethodInfo canSave = AccessTools.DeclaredMethod(typeof(Game), "CanSave", new Type[0]);
        /// <summary>"Sem atalho". O número muda a cada versão do jogo, então é lido na hora: gravado aqui, viraria outra tecla.</summary>
        public static readonly Action NoKey = (Action)Enum.Parse(typeof(Action), "NumActions");
        static Func<bool> ask; static Game asked;

        public static bool CanSave()
        {
            var g = Game.Instance;
            if (canSave == null) return true;
            if (asked != g) { asked = g; ask = (Func<bool>)Delegate.CreateDelegate(typeof(Func<bool>), g, canSave); }
            return ask();
        }
    }
}
