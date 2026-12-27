using System;
using UnityEngine;

namespace Bushido
{
    [Serializable]
    public class ModeRecord
    {
        public int plays, points, bestCombo, rank;
        public float average;   // best average total, 0..100
        public int wave;        // duel only
    }

    [Serializable]
    public class SaveData
    {
        const string Key = "bushido.save";
        const int Version = 1;

        public int version = Version;
        public ModeRecord[] records;              // indexed by ModeId
        public string weaponLeft = "", weaponRight = "";
        public bool rightHanded = true;
        public bool dualWield;
        public bool seated;
        public int stage;

        static SaveData current;
        public static SaveData Current => current ??= Load();

        public int MainHand => rightHanded ? 1 : 0;
        public ModeRecord Record(ModeId m) => records[(int)m];
        public string Weapon(int hand) => hand == 0 ? weaponLeft : weaponRight;

        public void SetWeapon(int hand, string id)
        {
            if (hand == 0) weaponLeft = id ?? ""; else weaponRight = id ?? "";
            dualWield = weaponLeft != "" && weaponRight != "";
        }

        /// Folds a finished run in. Returns true when it beat the previous best score.
        public bool Submit(in RunResult r, float average, int wave)
        {
            var rec = Record(r.mode);
            bool better = r.points > rec.points;
            rec.plays++;
            rec.points = Mathf.Max(rec.points, r.points);
            rec.bestCombo = Mathf.Max(rec.bestCombo, r.bestCombo);
            rec.rank = Mathf.Max(rec.rank, (int)r.rank);
            rec.average = Mathf.Max(rec.average, average);
            rec.wave = Mathf.Max(rec.wave, wave);
            Save();
            return better;
        }

        public void Save()
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(this));
            PlayerPrefs.Save();
        }

        static SaveData Load()
        {
            SaveData d = null;
            string json = PlayerPrefs.GetString(Key, "");
            if (json != "")
            {
                try { d = JsonUtility.FromJson<SaveData>(json); }
                catch (Exception) { d = null; }
                // Keep what could not be read, so a newer build can still recover it
                if (d == null || d.version > Version) { PlayerPrefs.SetString(Key + ".bad", json); d = null; }
            }
            d ??= new SaveData();
            d.Repair();
            return d;
        }

        void Repair()
        {
            version = Version;
            int modes = Enum.GetValues(typeof(ModeId)).Length;
            var old = records;
            records = new ModeRecord[modes];
            for (int i = 0; i < modes; i++)
            {
                var r = old != null && i < old.Length && old[i] != null ? old[i] : new ModeRecord();
                r.plays = Mathf.Max(0, r.plays);
                r.points = Mathf.Max(0, r.points);
                r.bestCombo = Mathf.Max(0, r.bestCombo);
                r.wave = Mathf.Max(0, r.wave);
                r.rank = Mathf.Clamp(r.rank, 0, (int)Rank.S);
                r.average = float.IsNaN(r.average) ? 0 : Mathf.Clamp(r.average, 0, 100);
                records[i] = r;
            }
            weaponLeft ??= "";
            weaponRight ??= "";
            if (!Enum.IsDefined(typeof(StageId), stage)) stage = 0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => current = null;
    }
}
