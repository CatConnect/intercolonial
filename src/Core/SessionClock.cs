using System;
using System.Linq;

namespace Intercolonial.Core
{
    /// <summary>
    /// Um relógio para todos. O anfitrião guarda pausa e velocidade; qualquer um pode mudar.
    /// Ninguém corre muito à frente do mais lento (<see cref="Pace"/>).
    /// </summary>
    public sealed partial class Session
    {
        const double ClockEvery = 0.5;
        /// <summary>Depois disso, quem não responde deixa de segurar o grupo.</summary>
        const double Silent = 15;
        /// <summary>Segundos de jogo de folga. Os relatos chegam com até 1 s de atraso, ou 3 s de jogo na velocidade máxima.</summary>
        const double FreeLead = 6, MaxLead = 12;
        /// <summary>Segundos com alguém num menu até poder seguir sem ele.</summary>
        const double MenuPatience = 20;

        bool myHold; double myTime = -1;
        double nextClock, pendingUntil;
        bool skipEntering; double waitingSince;

        public bool ClockKnown { get; private set; }
        public bool ClockPaused { get; private set; }
        public int ClockSpeed { get; private set; }
        public ulong PausedBy { get; private set; }
        public Wait Waiting { get; private set; }
        public ulong WaitingFor { get; private set; }
        /// <summary>Tempo de partida do mais lento entre os que estão jogando.</summary>
        public double GroupTime { get; private set; }

        void ResetClock()
        {
            ClockKnown = false; ClockPaused = false; ClockSpeed = 0; PausedBy = 0; Waiting = Wait.None; WaitingFor = 0;
            GroupTime = 0; skipEntering = false; nextClock = now; pendingUntil = 0; myTime = -1;
        }

        static bool Playing(Member p) => p.Place == Place.Colony || p.Place == Place.NoHub;
        bool Answers(Member p) => p.Id == net.LocalId || now - p.LastSeen < Silent;

        /// <summary>Há mais alguém nesta partida com quem dividir o relógio?</summary>
        public bool ClockShared => Connected && !HostSilent && MatchId != 0 && ClockKnown
            && Players.Any(p => p.Id != net.LocalId && (Playing(p) || Waiting == Wait.Entering && p.Id == WaitingFor));

        /// <summary>Segundos desde a última resposta do anfitrião.</summary>
        public double HostQuiet => State == SessionState.Joined && Find(HostId) is Member h ? now - h.LastSeen : 0;
        /// <summary>O anfitrião parou de responder: cada um segue sozinho até ele voltar.</summary>
        bool HostSilent => HostQuiet >= Silent;
        /// <summary>Alguém está num menu há tanto tempo que os outros podem seguir sem ele.</summary>
        public bool CanSkipMenu => Waiting == Wait.Menu && now - waitingSince > MenuPatience;

        /// <summary>Sozinho, o anfitrião usa os botões normais do jogo. A sala acompanha, para quem entrar encontrar tudo como está.</summary>
        public void MirrorClock(bool paused, int speed)
        {
            if (State != SessionState.Hosting || ClockPaused == paused && ClockSpeed == speed) return;
            ClockPaused = paused; ClockSpeed = speed; if (paused) PausedBy = net.LocalId;
        }

        public string NameOf(ulong id) => Find(id)?.Name ?? "?";

        /// <summary>Quanto da velocidade usar: 1 normalmente, menos quando este PC está à frente do grupo.</summary>
        public double Pace(double time)
        {
            double p = (MaxLead - (time - GroupTime)) / (MaxLead - FreeLead);
            return p < 0.35 ? 0 : Math.Min(1, p); // quase parado é parado: aí aparece o aviso
        }

        public void SetLocalClock(bool hold, double time)
        {
            myTime = time;
            if (myHold == hold) return;
            myHold = hold;
            if (Connected) SendState();
        }

        /// <summary>Alguém deste PC usou os botões do jogo.</summary>
        /// <param name="play">Apertou play, e não só mudou a velocidade: quem apertou não quer mais esperar.</param>
        public void RequestClock(bool paused, int speed, bool play = false)
        {
            if (State == SessionState.Hosting) { SetClock(net.LocalId, paused, speed, play); return; }
            if (State != SessionState.Joined) return;
            // Vale já neste PC; a resposta do anfitrião confirma.
            if (paused != ClockPaused) PausedBy = net.LocalId;
            ClockPaused = paused; ClockSpeed = speed; pendingUntil = now + 1;
            Send(HostId, new Msg { Type = MsgType.Clock, Num = speed | (paused ? 4 : 0) | (play ? 8 : 0) });
        }

        void SetClock(ulong by, bool paused, int speed, bool play)
        {
            if (speed > 2) return;
            if (play && Waiting == Wait.Entering) skipEntering = true;
            if (play && CanSkipMenu && Find(WaitingFor) is Member m) m.Skipped = true;
            if (paused && !ClockPaused) PausedBy = by;
            ClockPaused = paused; ClockSpeed = speed;
            SendClock();
        }

        void TickClock()
        {
            if (Waiting == Wait.None && HostQuiet > 3) SetWaiting(Wait.Slow, HostId);
            if (!Connected || MatchId == 0 || now < nextClock) return;
            nextClock = now + ClockEvery;
            SendState();
        }

        void SendClock()
        {
            if (State != SessionState.Hosting || MatchId == 0) return;
            foreach (var p in Players) if (Playing(p)) p.Arrived = true;
            foreach (var p in Players) if (!p.Hold) p.Skipped = false;
            // Só a primeira leva é esperada. Depois que ela entra, quem chegar não para ninguém.
            if (Players.Any(p => p.Arrived && Playing(p)) && !Players.Any(p => p.Place == Place.Choosing && !p.Arrived)) skipEntering = true;
            var playing = Players.Where(p => Playing(p) && p.Time >= 0 && Answers(p) && !p.Skipped).ToList();
            var last = playing.OrderBy(p => p.Time).FirstOrDefault();
            if (last != null) GroupTime = last.Time;

            Member who; var why = Wait.None;
            if ((who = Players.FirstOrDefault(p => Playing(p) && p.Hold && !p.Skipped && Answers(p))) != null) why = Wait.Menu;
            else if (FreshMatch && !skipEntering && (who = Players.FirstOrDefault(p => p.Place == Place.Choosing && !p.Arrived)) != null) why = Wait.Entering;
            else if (last != null && playing.Any(p => Pace(p.Time) <= 0)) { who = last; why = Wait.Slow; }
            SetWaiting(why, who?.Id ?? 0);
            ClockKnown = true;
            Broadcast(new Msg { Type = MsgType.Clock, Id = PausedBy, Id2 = WaitingFor, Time = GroupTime, Num = ClockSpeed | (ClockPaused ? 4 : 0) | (int)Waiting << 3 });
        }

        void SetWaiting(Wait why, ulong who)
        {
            if (Waiting != why || WaitingFor != who) waitingSince = now;
            Waiting = why; WaitingFor = who;
        }

        void ReadClock(Msg m)
        {
            if ((m.Num & 3) > 2 || m.Num >> 3 > (int)Wait.Slow) return;
            GroupTime = m.Time; SetWaiting((Wait)(m.Num >> 3), m.Id2); ClockKnown = true;
            bool paused = (m.Num & 4) != 0; int speed = m.Num & 3;
            // Um aviso que saiu antes do meu pedido não pode desfazer o que acabei de apertar.
            if (now < pendingUntil && (paused != ClockPaused || speed != ClockSpeed)) return;
            ClockPaused = paused; ClockSpeed = speed; PausedBy = m.Id;
        }
    }
}
