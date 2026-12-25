using System;
using System.Collections.Generic;
using System.Linq;
using Intercolonial.Core;

/// <summary>O anfitrião sai e a sala continua com outro.</summary>
static class HostTests
{
    public static void Run(Action<bool, string> Ok)
    {
        foreach (int late in new[] { 0, 5 })
        {
            var h = new Hub(); for (ulong i = 1; i <= 4; i++) h.Add(i, "J" + i);
            ulong owner = 1; foreach (var s in h.S.Values) s.NextHost = _ => owner;
            h.S[1].Host(); h.Run(1); for (ulong i = 2; i <= 4; i++) h.S[i].Join(1); h.Run(4);
            h.S[1].StartMatch(77, true, "SNDST-A-5-0-0-0|xy1"); h.S[1].SetPoints(new ulong[] { 5, 6 });
            foreach (var s in h.S.Values) { s.SetLocal(Place.Colony, "C", true); s.SetLocalClock(false, 100); } h.Run(3); h.S[2].RequestClock(false, 2); h.Run(2);
            int trades = 0, chats = 0; h.S[4].TradeReceived += (f, d) => { if (f == 3) trades++; }; h.S[4].ChatReceived += (f, t, c) => chats++;
            void Leave(ulong id) { h.S.Remove(id); foreach (var s in h.S.Values.ToList()) s.PeerLeft(id); }
            Leave(1); h.Run(late); owner = 3; h.Run(6);
            Ok(h.S[3].State == SessionState.Hosting && h.S[2].State == SessionState.Joined && h.S[4].State == SessionState.Joined, $"o anfitrião sai e outro assume (demora da Steam: {late} s)");
            Ok(h.S.Values.All(s => s.MatchId == 77 && s.World.StartsWith("SNDST") && s.Players.Count == 3 && s.HostId == 3 && s.HostPoints.SequenceEqual(new ulong[] { 5, 6 })), "mesma partida, mesmo mundo e mesmos saves");
            Ok(h.S.Values.All(s => s.ClockShared && s.ClockSpeed == 2 && !s.ClockPaused), "o relógio continua como estava");
            h.S[3].SendTrade(4, new byte[] { 1 }); h.S[2].Say("oi"); h.Run(1); Ok(trades == 1 && chats == 1, "comércio e conversa seguem");
            Leave(3); owner = 2; h.Run(6); Ok(h.S[2].State == SessionState.Hosting && h.S[4].HostId == 2 && h.S[4].State == SessionState.Joined, "e de novo, se o segundo também sair");
            Leave(2); owner = 4; h.Run(3); Ok(h.S[4].State == SessionState.Hosting && h.S[4].Players.Count == 1 && !h.S[4].ClockShared, "o último fica com a sala");
            var back = h.Add(1, "J1"); back.Join(4); h.Run(4); Ok(back.State == SessionState.Joined && back.MatchId == 77, "quem saiu volta como convidado");
        }
        {
            var h = new Hub(); for (ulong i = 1; i <= 3; i++) h.Add(i, "J" + i); foreach (var s in h.S.Values) s.NextHost = _ => 0;
            h.S[1].Host(); h.S[2].Join(1); h.S[3].Join(1); h.Run(4); h.S.Remove(1); h.S[2].PeerLeft(1); h.S[3].PeerLeft(1); h.Run(70);
            Ok(h.S[2].State == SessionState.Off && h.S[2].Problem != "", "sem ninguém para assumir, a sala fecha com aviso");
            // Quem chegou com a partida andando não para o relógio quando o anfitrião muda.
            h = new Hub(); for (ulong i = 1; i <= 3; i++) h.Add(i, "J" + i); ulong now = 1; foreach (var s in h.S.Values) s.NextHost = _ => now;
            h.S[1].Host(); h.S[2].Join(1); h.Run(4); h.S[1].StartMatch(77); foreach (ulong i in new ulong[] { 1, 2 }) { h.S[i].SetLocal(Place.Colony, "C", true); h.S[i].SetLocalClock(false, 100); } h.Run(3);
            h.S[3].Join(1); h.Run(4); h.S[3].SetLocal(Place.Choosing, "", false); h.Run(3); h.S[1].RequestClock(false, 1); h.Run(2); bool before = h.S[2].Waiting == Wait.None;
            h.S.Remove(1); now = 2; h.S[2].PeerLeft(1); h.S[3].PeerLeft(1); h.Run(8); Ok(before && h.S[2].State == SessionState.Hosting && h.S[2].Waiting == Wait.None && !h.S[2].ClockPaused, "quem ainda cria a colônia não para o relógio na troca de anfitrião");
            // Dois saem juntos: o novo anfitrião não fica esperando um fantasma.
            h = new Hub(); for (ulong i = 1; i <= 3; i++) h.Add(i, "J" + i); foreach (var s in h.S.Values) s.NextHost = _ => 2;
            h.S[1].Host(); h.S[2].Join(1); h.S[3].Join(1); h.Run(4); h.S.Remove(1); h.S.Remove(3); h.S[2].PeerLeft(1); h.Run(70); Ok(h.S[2].Players.Count == 1, "quem saiu junto não vira fantasma na lista");
        }
        {
            // Na rede local, com conexões de verdade: quem assume abre a sala, e o outro insiste até ela existir.
            int port = LanTests.Port + 90; var guest = LanLink.Join(9, "127.0.0.1", port, 20); System.Threading.Thread.Sleep(1500); var host = LanLink.Host(8, System.Net.IPAddress.Loopback, port); bool up = false;
            for (int i = 0; i < 120 && !up; i++) { while (guest.TryNext(out var e)) up |= e.Kind == LanEventKind.Up && e.Peer == 8; System.Threading.Thread.Sleep(100); }
            Ok(up && host.AddressOf(9) == "127.0.0.1", "na rede local, o convidado espera o novo anfitrião abrir a sala"); guest.Close(); host.Close();
        }
    }
}
