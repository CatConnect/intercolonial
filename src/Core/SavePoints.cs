using System;
using System.Collections.Generic;
using System.Linq;

namespace Intercolonial.Core
{
    /// <summary>
    /// Regras do save em grupo de uma colônia. Quem salva cria um ponto e avisa; quem recebe o aviso segura
    /// as mensagens de troca até salvar também. Um ponto só vale depois que o arquivo foi gravado.
    /// </summary>
    public sealed class SavePoints
    {
        const int Tries = 2; const double Again = 4; const int Keep = 40;

        readonly Session session; readonly Func<ulong> newId; readonly Action<ulong, byte[]> trade;
        /// <summary>Pontos de que esta colônia participou, do mais antigo ao mais novo. Vai dentro do save.</summary>
        public List<ulong> Points;
        readonly List<ulong> pending = new List<ulong>(); readonly Queue<KeyValuePair<ulong, byte[]>> held = new Queue<KeyValuePair<ulong, byte[]>>();
        List<ulong> added = new List<ulong>(); ulong mine; bool auto = true, mineAuto; int tries; double next;

        /// <summary>Não deu para salvar junto: as trocas continuam, sem este ponto.</summary>
        public event System.Action GaveUp;
        public bool Waiting => pending.Count > 0;

        public SavePoints(Session session, List<ulong> points, Func<ulong> newId, Action<ulong, byte[]> trade)
        {
            this.session = session; Points = points; this.newId = newId; this.trade = trade;
        }

        /// <summary>Outro jogador salvou.</summary>
        public void Want(ulong point, bool isAuto)
        {
            if (pending.Count == 0) { tries = 0; next = 0; auto = true; }
            pending.Add(point); auto &= isAuto;
        }

        // Enquanto falta salvar, uma troca nova não pode entrar: ficaria no meu save e não no do outro.
        public void Trade(ulong from, byte[] data)
        {
            if (Waiting) held.Enqueue(new KeyValuePair<ulong, byte[]>(from, data)); else trade(from, data);
        }

        /// <summary>Chama o save que falta. Se falhar, tenta de novo e, no fim, desiste sem prender as trocas.</summary>
        public void Pump(double now, Action<bool> save)
        {
            if (!Waiting || now < next) return;
            if (tries == Tries) { Release(); GaveUp?.Invoke(); return; }
            tries++; next = now + Again; save(auto);
        }

        /// <summary>O arquivo vai ser gravado agora: põe os pontos nele.</summary>
        public void Begin(bool together, bool isAuto)
        {
            mine = 0; mineAuto = isAuto; added = pending.ToList();
            if (added.Count == 0 && together) added.Add(mine = newId());
            Points.AddRange(added);
            if (Points.Count > Keep) Points.RemoveRange(0, Points.Count - Keep);
        }

        /// <summary>Fim da gravação. Devolve os pontos do arquivo, ou null se ele não vale.</summary>
        public List<ulong> End(bool ok)
        {
            var points = added; added = new List<ulong>();
            if (!ok) { Points.RemoveAll(points.Contains); return null; }
            if (mine != 0) session.AnnounceSave(mine, mineAuto);
            Release();
            return points;
        }

        void Release()
        {
            pending.Clear();
            while (held.Count > 0) { var m = held.Dequeue(); trade(m.Key, m.Value); }
        }

        /// <summary>Qual dos meus saves (do mais antigo ao mais novo) combina com o do anfitrião. -1 se nenhum.</summary>
        public static int Best(IList<ulong> host, IList<List<ulong>> saves, out bool same)
        {
            int best = -1, at = -1;
            for (int i = 0; i < saves.Count; i++)
                foreach (var p in saves[i]) { int k = host.IndexOf(p); if (k >= 0 && k >= at) { at = k; best = i; } }
            same = best >= 0 && at == host.Count - 1;
            return best;
        }
    }
}
