using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Intercolonial.Core;
using Klei.AI;
using UnityEngine;

namespace Intercolonial
{
    /// <summary>
    /// Um duplicante em palavras: tudo o que ele leva quando muda de colônia. Nomes que a outra colônia não conhece,
    /// de um pacote que ela não tem, ficam para trás na chegada.
    /// </summary>
    sealed class Person
    {
        public ulong Uid, HomeId; public string Name = "", Face = "", Home = "", Food = "", Hat = "", Gender = "", Germ = "";
        public int Voice, Germs, Age; public float Temp, Experience;
        public List<string> Traits = new List<string>(), Skills = new List<string>(), Granted = new List<string>(), Sick = new List<string>();
        public Dictionary<int, float> Likes = new Dictionary<int, float>(); public Dictionary<int, int> Duties = new Dictionary<int, int>();
        public List<AttributeLevels.LevelSaveLoad> Levels = new List<AttributeLevels.LevelSaveLoad>();
        public Dictionary<string, float> Feels = new Dictionary<string, float>(), Body = new Dictionary<string, float>();
        public List<Friend> Friends = new List<Friend>();

        /// <summary>O que é do corpo e segue viagem. O resto o jogo refaz.</summary>
        static readonly string[] amounts = { "Calories", "Stress", "HitPoints", "Stamina", "Bladder", "ImmuneLevel" };

        public static Person Of(MinionIdentity m)
        {
            var pass = Folk.Of(m); var r = m.GetComponent<MinionResume>(); var pe = m.GetComponent<PrimaryElement>();
            var p = new Person
            {
                Uid = pass.Uid, Name = Folk.Name(m), Face = m.nameStringKey ?? "", Gender = m.genderStringKey ?? "", Voice = m.voiceIdx, Age = Mathf.RoundToInt(GameClock.Instance.GetCycle() - m.arrivalTime),
                Home = pass.HomeId == 0 ? SaveGame.Instance.BaseName : pass.Home, HomeId = pass.HomeId == 0 ? Buildings.IntercolonialHub.Instance?.Trading.Colony ?? 0 : pass.HomeId, Food = pass.Food, Friends = pass.Friends,
                Traits = m.GetComponent<Traits>().GetTraitIds().Distinct().ToList(), Skills = r.MasteryBySkillID.Where(x => x.Value).Select(x => x.Key).ToList(), Granted = r.GrantedSkillIDs ?? new List<string>(), Hat = r.CurrentHat ?? "", Experience = r.TotalExperienceGained,
                Temp = pe.Temperature, Germ = pe.DiseaseIdx == byte.MaxValue ? "" : Db.Get().Diseases[pe.DiseaseIdx].Id, Germs = pe.DiseaseIdx == byte.MaxValue ? 0 : pe.DiseaseCount
            };
            foreach (var a in r.AptitudeBySkillGroup) p.Likes[a.Key.HashValue] = a.Value;
            foreach (var a in m.GetComponent<ChoreConsumer>().GetChoreGroupPriorities()) p.Duties[a.Key.HashValue] = a.Value.priority;
            var l = m.GetComponent<AttributeLevels>(); l.OnSerializing(); p.Levels.AddRange(l.SaveLoadLevels);
            foreach (var e in m.GetComponent<Effects>().GetAllEffectsForSerialization()) if (e.saved) p.Feels[e.id] = e.timeRemaining;
            foreach (var a in amounts) { var x = Db.Get().Amounts.TryGet(a)?.Lookup(m.gameObject); if (x != null) p.Body[a] = x.value; }
            foreach (var s in m.GetComponent<MinionModifiers>().sicknesses) p.Sick.Add(s.Sickness.Id);
            return p;
        }

        // ---- na rede e no save ----

        public byte[] Pack()
        {
            using (var ms = new MemoryStream())
            {
                using (var w = new BinaryWriter(new DeflateStream(ms, System.IO.Compression.CompressionLevel.Optimal, true)))
                {
                    void S(IEnumerable<string> l) { var a = l.Take(60).ToList(); w.Write((byte)a.Count); foreach (var x in a) w.Write(x); }
                    w.Write((byte)1); w.Write(Uid); w.Write(HomeId); foreach (var x in new[] { Name, Face, Home, Food, Hat, Gender, Germ }) w.Write(x); w.Write(Voice); w.Write(Germs); w.Write(Age); w.Write(Temp); w.Write(Experience);
                    S(Traits); S(Skills); S(Granted); S(Sick);
                    w.Write((byte)Likes.Count); foreach (var x in Likes) { w.Write(x.Key); w.Write(x.Value); }
                    w.Write((byte)Duties.Count); foreach (var x in Duties) { w.Write(x.Key); w.Write(x.Value); }
                    w.Write((byte)Levels.Count); foreach (var x in Levels) { w.Write(x.attributeId); w.Write(x.experience); w.Write(x.level); }
                    foreach (var d in new[] { Feels, Body }) { var a = d.Take(60).ToList(); w.Write((byte)a.Count); foreach (var x in a) { w.Write(x.Key); w.Write(x.Value); } }
                    var fs = Friends.Take(Folk.MaxFriends).ToList(); w.Write((byte)fs.Count); foreach (var f in fs) { w.Write(f.Uid); w.Write(f.Colony); w.Write(f.Name); w.Write(f.Home); w.Write(f.Talks); w.Write(f.Dead); }
                }
                return ms.ToArray();
            }
        }

        /// <summary>Null se não dá para entender. Os limites valem porque isto vem de outro PC.</summary>
        public static Person Read(byte[] data)
        {
            if (data == null) return null;
            try
            {
                var plain = new MemoryStream(); using (var z = new DeflateStream(new MemoryStream(data), CompressionMode.Decompress)) { var b = new byte[4096]; for (int n; (n = z.Read(b, 0, b.Length)) > 0;) { plain.Write(b, 0, n); if (plain.Length > 100000) return null; } }
                plain.Position = 0;
                using (var r = new BinaryReader(plain))
                {
                    if (r.ReadByte() != 1) return null;
                    string T(int max = 80) => Codec.Clip(r.ReadString(), max); float F() { float f = r.ReadSingle(); return float.IsNaN(f) || float.IsInfinity(f) ? 0 : f; }
                    List<string> S() { var l = new List<string>(); for (int n = r.ReadByte(); n > 0; n--) l.Add(T()); return l; }
                    var p = new Person { Uid = r.ReadUInt64(), HomeId = r.ReadUInt64(), Name = Codec.Safe(T(40)), Face = T(), Home = T(Codec.MaxName), Food = T(), Hat = T(), Gender = T(), Germ = T(), Voice = r.ReadInt32(), Germs = Mathf.Clamp(r.ReadInt32(), 0, 10000000), Age = r.ReadInt32(), Temp = Mathf.Clamp(F(), 250, 340), Experience = Mathf.Clamp(F(), 0, 1e8f), Traits = S(), Skills = S(), Granted = S(), Sick = S() };
                    for (int n = r.ReadByte(); n > 0; n--) p.Likes[r.ReadInt32()] = F();
                    for (int n = r.ReadByte(); n > 0; n--) p.Duties[r.ReadInt32()] = Mathf.Clamp(r.ReadInt32(), 0, 5);
                    for (int n = r.ReadByte(); n > 0; n--) p.Levels.Add(new AttributeLevels.LevelSaveLoad { attributeId = T(), experience = F(), level = Mathf.Clamp(r.ReadInt32(), 0, 100) });
                    foreach (var d in new[] { p.Feels, p.Body }) for (int n = r.ReadByte(); n > 0; n--) d[T()] = F();
                    for (int n = r.ReadByte(); n > 0; n--) p.Friends.Add(new Friend { Uid = r.ReadUInt64(), Colony = r.ReadUInt64(), Name = T(40), Home = T(40), Talks = r.ReadInt32(), Dead = r.ReadBoolean() });
                    return p;
                }
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException || e is ArgumentException || e is FormatException) { return null; }
        }

        // ---- na tela ----

        static readonly Dictionary<string, Person> seen = new Dictionary<string, Person>();
        public static void Learn(IEnumerable<Good> goods) { foreach (var g in goods) if (g.Data != null && !seen.ContainsKey(g.Tag)) Of(g); }
        public static Person Of(Good g)
        {
            var p = Read(g.Data); if (p == null) return null;
            if (seen.Count > 300) seen.Clear(); seen[g.Tag] = p; return p;
        }
        public static Person Of(string tag) => seen.TryGetValue(tag, out var p) ? p : null;
        public static string NameOf(string tag) => Of(tag)?.Name ?? L.T("alguém");
        static Personality Self(string face) => face == "" ? null : Db.Get().Personalities.GetPersonalityFromNameStringKey(face);
        /// <summary>O rosto que o jogo usa quando um duplicante sonha com outro.</summary>
        public static Sprite Portrait(string face) { var s = Self(face)?.GetMiniIcon(); return s != null ? s : Assets.GetSprite("unknown"); }
        public Sprite Icon => Portrait(Face);

        /// <summary>No que é bom e como é, sem números: é o que se conta de alguém pelo rádio.</summary>
        public string About
        {
            get
            {
                var good = Levels.Where(l => l.level > 1).OrderByDescending(l => l.level).Take(2).Select(l => Db.Get().Attributes.TryGet(l.attributeId)?.Name).Where(n => n != null).Select(STRINGS.UI.StripLinkFormatting).ToList();
                var odd = Traits.Select(t => Db.Get().traits.TryGet(t)).Where(t => t != null && t.ValidStarterTrait && t.Name != "").Select(t => STRINGS.UI.StripLinkFormatting(t.Name)).Take(3).ToList();
                string s = good.Count > 0 ? L.T("Bom em: {0}", string.Join(", ", good)) : L.T("Ainda está descobrindo no que é bom.");
                if (odd.Count > 0) s += "\n" + L.T("Jeito de ser: {0}", string.Join(", ", odd));
                var best = Friends.Where(f => f.Talks >= Bonds.Friendly && !f.Dead).OrderByDescending(f => f.Talks).FirstOrDefault(); if (best != null) s += "\n" + L.T("Amizade: {0}, de {1}", UI.Ui.Safe(best.Name), UI.Ui.Safe(best.Home));
                if (Food != "" && Assets.TryGetPrefab(Food) != null) s += "\n" + L.T("Prato de casa: {0}", Buildings.DockStock.Name(Food));
                return s;
            }
        }

        // ---- chegar e partir ----

        /// <summary>A pessoa sai da cabine. Se ela já mora aqui, ninguém entra de novo.</summary>
        public GameObject Arrive(Vector3 pos)
        {
            var here = Folk.Find(Uid); if (here != null) { Mod.Log(Name + " já estava aqui."); return here.gameObject; }
            var db = Db.Get(); var self = Self(Face); if (self == null || self.model != GameTags.Minions.Models.Standard) { var faces = db.Personalities.resources.Where(x => x.model == GameTags.Minions.Models.Standard && !x.Disabled).ToList(); self = faces[(int)(Uid % (ulong)faces.Count)]; } // um rosto de um pacote que não temos
            var s = new MinionStartingStats(self) { Name = Name, voiceIdx = Mathf.Clamp(Voice, 0, 3) };
            var traits = Traits.Select(t => db.traits.TryGet(t)).Where(t => t != null).ToList();
            // O jeito de reagir ao estresse e à alegria também são traços: os sorteados aqui saem para os dele entrarem.
            var own = s.Traits; var basis = own[0]; own.Clear(); own.Add(basis); own.AddRange(traits.Where(t => t != basis)); s.StartingLevels.Clear(); s.skillAptitudes.Clear();
            var stress = traits.Find(t => TUNING.DUPLICANTSTATS.STRESSTRAITS.Any(x => x.id == t.Id)); var joy = traits.Find(t => TUNING.DUPLICANTSTATS.JOYTRAITS.Any(x => x.id == t.Id));
            if (stress != null) { own.Remove(stress); s.stressTrait = stress; } if (joy != null) { own.Remove(joy); s.joyTrait = joy; }
            var body = Assets.GetPrefab(self.model); var go = Util.KInstantiate(body); try { Settle(go, body, s, pos); } catch { Util.KDestroyGameObject(go); throw; }
            return go;
        }

        void Settle(GameObject go, GameObject body, MinionStartingStats s, Vector3 pos)
        {
            var db = Db.Get(); go.name = body.name; go.SetActive(true); go.transform.SetLocalPosition(pos); s.Apply(go);
            var m = go.GetComponent<MinionIdentity>(); m.ValidateProxy(); // o jogo só faz isto no quadro seguinte, e o passaporte depende do registro de bens
            m.arrivalTime = GameClock.Instance.GetCycle() - Age;
            var r = go.GetComponent<MinionResume>(); var likes = Likes.Where(x => db.SkillGroups.resources.Any(g => g.IdHash.HashValue == x.Key)).ToDictionary(x => new HashedString(x.Key), x => x.Value);
            foreach (var g in db.SkillGroups.resources) if (likes.TryGetValue(g.IdHash, out float v)) r.SetAptitude(g.IdHash, v);
            r.RestoreResume(new Dictionary<string, bool>(), r.AptitudeBySkillGroup, new List<string>(), Experience);
            // Um a um, como no jogo: cada habilidade liga o que ela permite fazer.
            foreach (var k in Granted.Where(k => db.Skills.TryGet(k) != null)) r.GrantSkill(k);
            foreach (var k in Skills.Where(k => db.Skills.TryGet(k) != null && !r.HasMasteredSkill(k)).Where(k => !db.Skills.Get(k).deprecated).OrderBy(k => db.Skills.Get(k).tier)) r.MasterSkill(k);
            go.GetComponent<ChoreConsumer>().RemoveUrge(db.Urges.LearnSkill);
            if (Hat != "" && r.GetAllHats().Any(h => h.Hat == Hat)) { r.SetHats(Hat, Hat); r.ApplyTargetHat(); }
            var l = go.GetComponent<AttributeLevels>(); foreach (var x in Levels) { l.SetExperience(x.attributeId, x.experience); l.SetLevel(x.attributeId, x.level); }
            Immigration.Instance.ApplyDefaultPersonalPriorities(go); var c = go.GetComponent<ChoreConsumer>(); foreach (var g in db.ChoreGroups.resources) if (Duties.TryGetValue(g.IdHash.HashValue, out int n)) c.SetPersonalPriority(g, n);
            var e = go.GetComponent<Effects>(); foreach (var x in Feels) if (db.effects.Exists(x.Key)) { var i = e.Add(x.Key, true); if (i != null) i.timeRemaining = x.Value; }
            Feel(go);
            go.GetComponent<PrimaryElement>().Temperature = Temp;
            Folk.Settle(m, this);
        }

        /// <summary>A fome, o cansaço, o estresse e os germes de antes da viagem.</summary>
        public void Feel(GameObject go)
        {
            foreach (var x in Body) { var a = amounts.Contains(x.Key) ? Db.Get().Amounts.TryGet(x.Key)?.Lookup(go) : null; if (a != null) a.SetValue(Mathf.Clamp(x.Value, 0, a.GetMax())); }
            var pe = go.GetComponent<PrimaryElement>(); var db = Db.Get(); if (Germs > 0 && Germ != "" && pe.DiseaseCount == 0) { byte d = db.Diseases.GetIndex(new HashedString(Germ)); if (d != byte.MaxValue) pe.AddDisease(d, Germs, "Intercolonial"); }
            var sick = go.GetComponent<MinionModifiers>().sicknesses; foreach (var x in Sick) if (db.Sicknesses.Exists(x) && !sick.Has(db.Sicknesses.Get(x))) sick.Infect(new SicknessExposureInfo(x, L.T("Trouxe de {0}", UI.Ui.Safe(Home))));
        }

        /// <summary>Some da base e vira carga.</summary>
        public static Good Slip(MinionIdentity m) { var p = Of(m); Leave(m); return new Good { Tag = People.Tag(p.Uid), Amount = 1, Temp = 300, Data = p.Pack() }; }

        /// <summary>Tira alguém desta colônia: o que é daqui fica aqui.</summary>
        public static void Leave(MinionIdentity m)
        {
            m.GetSoleOwner().UnassignAll(); m.GetEquipment().UnequipAll(); m.GetComponent<Storage>()?.DropAll();
            Util.KDestroyGameObject(m.gameObject);
        }
    }
}
