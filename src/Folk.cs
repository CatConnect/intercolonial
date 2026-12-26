using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Intercolonial.Core;
using UnityEngine;

namespace Intercolonial
{
    /// <summary>Alguém de outra colônia com quem um duplicante daqui conversa.</summary>
    sealed class Friend { public ulong Uid, Colony; public string Name = "", Home = ""; public int Talks; public bool Dead; }

    /// <summary>O que o mod sabe de um duplicante e o jogo não: o número dele na galáxia, de onde veio e com quem fala.</summary>
    sealed class Passport
    {
        public int Proxy; public ulong Uid; public string Name = "";
        /// <summary>A colônia de onde veio. Vazio: nasceu aqui.</summary>
        public string Home = ""; public ulong HomeId; public string Food = ""; public int Since;
        public bool Dead;
        /// <summary>Foi embora para esta colônia, no ciclo <see cref="Since"/>. Zero: mora aqui.</summary>
        public ulong Away;
        /// <summary>1: chegou escondido e o jogador ainda não decidiu. <see cref="From"/>: a colônia de onde saiu.</summary>
        public byte Came; public ulong From;
        public List<Friend> Friends = new List<Friend>();
    }

    /// <summary>
    /// Os passaportes ficam na Central, e não nos duplicantes: assim nada nosso entra neles e o save abre sem o mod.
    /// A chave é o registro de bens do duplicante, que o jogo mantém o mesmo até dentro de um foguete.
    /// </summary>
    static class Folk
    {
        public static readonly List<Passport> All = new List<Passport>();

        public const int MaxFriends = 6;
        static int Key(MinionIdentity m) { var p = m == null || m.assignableProxy == null ? null : m.assignableProxy.Get(); return p == null ? 0 : p.GetComponent<KPrefabID>().InstanceID; }

        public static Passport Of(MinionIdentity m)
        {
            int k = Key(m); if (k == 0) return new Passport();
            var p = Issue(k, m.nameStringKey, m.arrivalTime); p.Name = Name(m); return p;
        }

        /// <summary>
        /// O número de alguém nasce do que ele é, e não de um sorteio: um save antigo, de antes de alguém olhar para ele, precisa dar o mesmo.
        /// O dia da chegada e o rosto separam quem, em duas histórias diferentes, ganhou o mesmo registro de bens.
        /// </summary>
        public static Passport Issue(int proxy, string face, float arrival)
        {
            var p = All.Find(x => x.Proxy == proxy); if (p != null) return p;
            ulong h = 14695981039346656037; foreach (char c in (Buildings.IntercolonialHub.Instance?.Trading?.Colony ?? 0) + "|" + proxy + "|" + face + "|" + Mathf.RoundToInt(arrival)) h = unchecked((h ^ c) * 1099511628211);
            All.Add(p = new Passport { Proxy = proxy, Uid = h == 0 ? 1 : h, Since = GameUtil.GetCurrentCycle() }); return p;
        }

        public static string Name(MinionIdentity m) => STRINGS.UI.StripLinkFormatting(m.GetProperName());
        public static IEnumerable<MinionIdentity> Live => Components.LiveMinionIdentities.Items.Where(m => m != null && !m.HasTag(GameTags.Dead));
        /// <summary>Quem acabou de chegar só entra na lista do jogo no quadro seguinte.</summary>
        static MinionIdentity fresh;
        public static MinionIdentity Find(ulong uid) => uid == 0 ? null : Live.FirstOrDefault(m => Of(m).Uid == uid) ?? (fresh != null && !fresh.HasTag(GameTags.Dead) && Key(fresh) != 0 && Of(fresh).Uid == uid ? fresh : null);
        /// <summary>Quantos ficam, sem contar quem já foi chamado para uma cabine ou prometido a outra colônia.</summary>
        public static int Staying => Live.Count(m => !Leaving(Of(m).Uid));
        public static bool Leaving(ulong uid) => Buildings.Cabin.All.Any(c => c.Uid == uid) || Buildings.IntercolonialHub.Instance?.Trading?.Deals.Any(d => d.Mine && d.State == DealState.Open && d.Give.Any(g => g.Tag == People.Tag(uid))) == true;

        /// <summary>Quem acabou de chegar. Se já morou aqui, retoma o passaporte antigo.</summary>
        public static void Settle(MinionIdentity m, Person who)
        {
            var p = All.Find(x => x.Uid == who.Uid); if (p == null) All.Add(p = new Passport { Uid = who.Uid });
            var hub = Buildings.IntercolonialHub.Instance; bool born = hub != null && who.HomeId == hub.Trading.Colony;
            fresh = m; p.Proxy = Key(m); p.Name = who.Name; p.Home = born ? "" : who.Home; p.HomeId = born ? 0 : who.HomeId; p.Food = who.Food; p.Since = GameUtil.GetCurrentCycle(); p.Away = 0; p.Came = 0; p.Dead = false; p.Friends = who.Friends;
        }

        /// <summary>Embarcou: a colônia ainda quer notícias dele.</summary>
        public static void Left(ulong uid, ulong colony) { var p = All.Find(x => x.Uid == uid); if (p == null) return; p.Proxy = 0; p.Away = colony; p.Since = GameUtil.GetCurrentCycle(); }
        public static Passport Gone(ulong uid) => All.Find(x => x.Uid == uid && x.Away != 0);

        public static byte[] Save()
        {
            using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms))
            {
                w.Write((byte)2); w.Write(All.Count);
                foreach (var p in All)
                {
                    w.Write(p.Proxy); w.Write(p.Uid); w.Write(p.Name); w.Write(p.Home); w.Write(p.HomeId); w.Write(p.Food); w.Write(p.Since); w.Write(p.Dead); w.Write(p.Away); w.Write(p.Came); w.Write(p.From); w.Write(p.Friends.Count);
                    foreach (var f in p.Friends) { w.Write(f.Uid); w.Write(f.Colony); w.Write(f.Name); w.Write(f.Home); w.Write(f.Talks); w.Write(f.Dead); }
                }
                w.Flush(); return ms.ToArray();
            }
        }

        public static void Load(byte[] data)
        {
            All.Clear(); if (data == null || data.Length == 0) return;
            try
            {
                using (var r = new BinaryReader(new MemoryStream(data)))
                {
                    int v = r.ReadByte(); if (v < 1 || v > 2) return;
                    for (int n = r.ReadInt32(); n > 0; n--)
                    {
                        var p = new Passport { Proxy = r.ReadInt32(), Uid = r.ReadUInt64(), Name = r.ReadString(), Home = r.ReadString(), HomeId = r.ReadUInt64(), Food = r.ReadString(), Since = r.ReadInt32(), Dead = r.ReadBoolean() };
                        if (v > 1) { p.Away = r.ReadUInt64(); p.Came = r.ReadByte(); p.From = r.ReadUInt64(); }
                        for (int k = r.ReadInt32(); k > 0; k--) p.Friends.Add(new Friend { Uid = r.ReadUInt64(), Colony = r.ReadUInt64(), Name = r.ReadString(), Home = r.ReadString(), Talks = r.ReadInt32(), Dead = r.ReadBoolean() });
                        All.Add(p);
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is ArgumentException) { Mod.Log("Passaportes ilegíveis: " + e.Message); }
        }
    }
}
