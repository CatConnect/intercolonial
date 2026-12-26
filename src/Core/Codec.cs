using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Intercolonial.Core
{
    public enum MsgType : byte { Hello = 1, Welcome, Reject, Players, Chat, Ping, Pong, State, Again, Clock, Trade, Save, SaveAck }

    /// <summary>Onde o jogador está. A colônia só conta quando a central já existe.</summary>
    public enum Place : byte { Menu, Choosing, Colony, NoHub }

    public sealed class Member
    {
        public ulong Id;
        string name = "", colony = "";
        public string Name { get => name; set { name = value; Journal.Know(value); } }
        public double LastSeen;
        public int LatencyMs = -1;
        public Place Place;
        public string Colony { get => colony; set { colony = value; Journal.Know(value); } }
        /// <summary>O duplicante que representa o jogador nas telas.</summary>
        public byte Face;
        /// <summary>Central com energia.</summary>
        public bool Online;
        /// <summary>O jogo dele está parado por algo só dele, como um menu aberto.</summary>
        public bool Hold;
        /// <summary>Tempo de partida simulado no PC dele. Negativo: ainda não acertou o relógio. Só o anfitrião usa.</summary>
        public double Time = -1;
        /// <summary>Já entrou na colônia nesta partida, ou chegou depois do começo: ninguém espera por ele.</summary>
        public bool Arrived;
        /// <summary>Num menu há muito tempo: o grupo decidiu seguir sem ele. Só o anfitrião usa.</summary>
        public bool Skipped;
        /// <summary>O IP na rede local, contado pelo anfitrião. Só serve para a sala continuar se ele sair.</summary>
        public string Address = "";
    }

    /// <summary>Uma mensagem de rede. Cada tipo usa só os campos de que precisa.</summary>
    public sealed class Msg
    {
        public MsgType Type;
        public ulong Id;
        public string Text = "";
        public string Extra = "";
        public double Time;
        public int Num;
        public ulong Id2;
        public byte[] Data = new byte[0];
        public List<Member> Players = new List<Member>();
    }

    public static class Codec
    {
        public const byte Protocol = 11;
        /// <summary>Um texto de outro jogador não pode mexer na formatação da tela.</summary>
        public static string Safe(string s) => (s ?? "").Replace('<', '‹').Replace('>', '›').Replace('{', '(').Replace('}', ')').Replace('\n', ' ');
        public const int MaxBytes = 16 * 1024;
        public const int MaxText = 500;
        public const int MaxName = 64;
        public const int MaxPlayers = 4;

        public static string Clip(string s, int max = MaxText)
        {
            s = s ?? "";
            return s.Length <= max ? s : s.Substring(0, max);
        }

        public static byte[] Encode(Msg m)
        {
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms, Encoding.UTF8))
            {
                w.Write((byte)'I'); w.Write((byte)'C'); w.Write(Protocol); w.Write((byte)m.Type);
                w.Write(m.Id); w.Write(Clip(m.Text)); w.Write(Clip(m.Extra)); w.Write(m.Time); w.Write(m.Num); w.Write(m.Id2);
                w.Write(m.Data.Length); w.Write(m.Data);
                w.Write((byte)m.Players.Count);
                foreach (var p in m.Players) { w.Write(p.Id); w.Write(Clip(p.Name, MaxName)); w.Write(p.LatencyMs); w.Write((byte)p.Place); w.Write(Clip(p.Colony, MaxName)); w.Write(p.Online); w.Write(p.Face); w.Write(Clip(p.Address, MaxName)); }
                w.Flush();
                return ms.ToArray();
            }
        }

        /// <summary>Devolve null para qualquer coisa malformada: os dados vêm de outro PC.</summary>
        public static Msg Decode(byte[] data)
        {
            if (data == null || data.Length < 4 || data.Length > MaxBytes) return null;
            try
            {
                using (var r = new BinaryReader(new MemoryStream(data), Encoding.UTF8))
                {
                    if (r.ReadByte() != 'I' || r.ReadByte() != 'C' || r.ReadByte() != Protocol) return null;
                    var m = new Msg { Type = (MsgType)r.ReadByte() };
                    if (!Enum.IsDefined(typeof(MsgType), m.Type)) return null;
                    m.Id = r.ReadUInt64();
                    m.Text = Clip(r.ReadString()); m.Extra = Clip(r.ReadString()); m.Time = r.ReadDouble(); m.Num = r.ReadInt32(); m.Id2 = r.ReadUInt64();
                    int size = r.ReadInt32(); if (size < 0 || size > MaxBytes) return null;
                    m.Data = r.ReadBytes(size); if (m.Data.Length != size) return null;
                    int n = r.ReadByte();
                    if (n > MaxPlayers) return null;
                    for (int i = 0; i < n; i++)
                    {
                        var p = new Member { Id = r.ReadUInt64(), Name = Clip(r.ReadString(), MaxName), LatencyMs = r.ReadInt32(), Place = (Place)r.ReadByte(), Colony = Clip(r.ReadString(), MaxName), Online = r.ReadBoolean(), Face = r.ReadByte(), Address = Clip(r.ReadString(), MaxName) };
                        if (p.Place > Place.NoHub) return null;
                        m.Players.Add(p);
                    }
                    return m;
                }
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException) { return null; }
        }
    }
}
