using Intercolonial.Core;
using UnityEngine;

namespace Intercolonial
{
    /// <summary>O duplicante que representa cada jogador. São retratos do próprio jogo, iguais em todos os PCs.</summary>
    static class Faces
    {
        const string Key = "IntercolonialFace";
        /// <summary>A ordem viaja pela rede: só acrescente no fim.</summary>
        static readonly string[] names =
        {
            "Meep", "Ada", "Bubbles", "Stinky", "Mae", "Harold", "Ellie", "Turner", "Camille", "Otto", "Pei", "Burt", "Lindsay", "Travaldo", "Ruby", "Gossmann",
            "Catalina", "Nails", "Marie", "Jean", "Banhi", "Abe", "Quinn", "Max", "Nisbet", "Ren", "Liam", "Rowan", "Hassan", "Leira", "Devon", "Frankie", "Nikola", "Joshua", "Ashkan", "Ari"
        };

        public static Sprite Of(byte face) => Assets.GetSprite("dreamIcon_" + names[face % names.Length]) ?? Unknown;
        public static Sprite Of(ulong player)
        {
            var s = Mod.Room?.Session;
            var p = s?.Players.Find(x => x.Id == player);
            return p == null ? player == Mod.Room?.LocalId && s != null ? Of(s.Face) : Unknown : Of(p.Face);
        }
        public static Sprite Unknown => Assets.GetSprite("dreamIcon_Unknown") ?? Assets.GetSprite("unknown");

        /// <summary>O escolhido da última vez, ou um sorteado na primeira.</summary>
        public static byte Mine
        {
            get
            {
                int f = KPlayerPrefs.GetInt(Key, -1);
                if (f < 0 || f >= names.Length) { f = Random.Range(0, names.Length); KPlayerPrefs.SetInt(Key, f); KPlayerPrefs.Save(); }
                return (byte)f;
            }
        }

        public static void Next()
        {
            var s = Mod.Room.Session;
            s.SetFace((byte)((s.Face + 1) % names.Length));
            KPlayerPrefs.SetInt(Key, s.Face); KPlayerPrefs.Save();
        }
    }

    /// <summary>Sons do próprio jogo.</summary>
    static class Sounds
    {
        public static void Ui(string name) { var s = GlobalAssets.GetSound(name, true); if (s != null) KFMOD.PlayUISound(s); else Mod.Log("Som não encontrado: " + name); }
        /// <summary>Um som do mapa tocado junto do ouvinte, como o jogo faz nos menus: na posição zero ele ficaria longe demais.
        /// Na pausa o jogo muda os sons do mapa, então vai o aviso comum, assim como se esta versão do jogo não tiver o som.</summary>
        public static void Near(string name)
        {
            var s = GlobalAssets.GetSound(name, true);
            var ear = SoundListenerController.Instance;
            if (s != null && ear != null && !SpeedControlScreen.Instance.IsPaused) KFMOD.PlayOneShot(s, ear.transform.GetPosition()); else Ui("Notification");
        }
        public const string Found = "SupplyCloset_Print_Succeed", Closed = "SupplyCloset_Bartering_Succeed", Undone = "SupplyCloset_Bartering_Failed", Arrived = "NewBuildable_Embellishment", Signal = "MissonControlStation_satellite_signal";
    }
}
