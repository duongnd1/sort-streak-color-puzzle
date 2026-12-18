using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace SortStreak
{
    // One sealed snapshot is the commit point. PlayerPrefs remains the compatibility
    // view for old screens. Only absolute, idempotent writes may enter the journal.
    internal sealed class CampaignLedger
    {
        [Serializable]
        internal sealed class Entry
        {
            public string key;
            public int value;
        }

        [Serializable]
        internal sealed class Snapshot
        {
            public int schema=1;
            public string transaction, seasonJson;
            public List<Entry> writes=new List<Entry>();
            public PlayerSkill skill=new PlayerSkill();
            public CampaignRound round=new CampaignRound();
            public CoinBonus bonus;
            public SpecialChallenge special=new SpecialChallenge();

            internal int Read(string key)
            {
                foreach(var e in writes) if(e.key==key) return e.value;
                return PlayerPrefs.GetInt(key,key==RewardEconomy.UndoStock ? RewardEconomy.InitialUndos : 0);
            }

            internal void Put(string key,int value)
            {
                foreach(var e in writes) if(e.key==key) {e.value=value;return;}
                writes.Add(new Entry{key=key,value=value});
            }
        }

        const string KeyId="SortStreak.Save.Key.1";
        const string Applied="SortStreak.Save.Applied.1";
        readonly string path;
        readonly byte[] cipherKey,macKey;
        internal Snapshot Current { get; private set; }
        internal Snapshot Pending { get; private set; }
#if UNITY_EDITOR
        internal Action<string> checkpoint;
#endif
        void Checkpoint(string stage)
        {
#if UNITY_EDITOR
            checkpoint?.Invoke(stage);
#endif
        }

        internal static CampaignLedger Open()
        {
            string encoded=PlayerPrefs.GetString(KeyId,"");
            if(encoded.Length==0)
            {
                byte[] key=new byte[64];
                using(var rng=RandomNumberGenerator.Create()) rng.GetBytes(key);
                encoded=Convert.ToBase64String(key);
                PlayerPrefs.SetString(KeyId,encoded);
                PlayerPrefs.Save();
            }
            byte[] keys=Convert.FromBase64String(encoded);
            if(keys.Length!=64) throw new InvalidDataException("Invalid campaign key");
            string name;
            using(var sha=SHA256.Create()) name=BitConverter.ToString(sha.ComputeHash(keys),0,12).Replace("-","");
            return new CampaignLedger(Path.Combine(Application.persistentDataPath,"campaign-"+name+".sav"),keys);
        }

        internal CampaignLedger(string location,byte[] keys)
        {
            path=location;
            cipherKey=new byte[32]; macKey=new byte[32];
            Buffer.BlockCopy(keys,0,cipherKey,0,32);
            Buffer.BlockCopy(keys,32,macKey,0,32);
            Current=File.Exists(path) ? Decode(File.ReadAllBytes(path)) : new Snapshot();
            if(!string.IsNullOrEmpty(Current.transaction) && PlayerPrefs.GetString(Applied)!=Current.transaction)
                Project(Current);
        }

        internal Snapshot Begin()
        {
            if(Pending!=null) throw new InvalidOperationException("Campaign commit still pending");
            return new Snapshot {skill=Current.skill.Copy(),round=Current.round.Copy(),bonus=Current.bonus,special=Current.special.Copy()};
        }

        internal void Commit(Snapshot next)
        {
            if(Pending!=null) throw new InvalidOperationException("Previous campaign write unfinished");
            next.transaction=Guid.NewGuid().ToString("N");
            Pending=next;
            Flush();
        }

        internal void Flush()
        {
            var next=Pending;
            if(next==null) return;
            if(Current!=next)
            {
                byte[] bytes=Encode(next);
                string temp=path+".tmp";
                using(var f=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
                {
                    f.Write(bytes,0,bytes.Length);
                    f.Flush(true);
                }
                Checkpoint("before-replace");
                if(File.Exists(path)) File.Replace(temp,path,null);
                else File.Move(temp,path);
                Current=next;
                Checkpoint("after-replace");
            }
            Project(next);
            Pending=null;
        }

        void Project(Snapshot snapshot)
        {
            if(snapshot.writes.Count==0 && string.IsNullOrEmpty(snapshot.seasonJson)) return;
            foreach(var e in snapshot.writes)
            {
                PlayerPrefs.SetInt(e.key,e.value);
                Checkpoint("write:"+e.key);
            }
            if(!string.IsNullOrEmpty(snapshot.seasonJson))
                PlayerPrefs.SetString("SortStreak.Rank.Season",snapshot.seasonJson);
            // Persist projections before marking this transaction as applied.
            PlayerPrefs.Save();
            Checkpoint("before-marker");
            PlayerPrefs.SetString(Applied,snapshot.transaction);
            PlayerPrefs.Save();
        }

        byte[] Encode(Snapshot value)
        {
            var plain=Encoding.UTF8.GetBytes(JsonUtility.ToJson(value));
            using(var aes=Aes.Create())
            using(var mac=new HMACSHA256(macKey))
            {
                aes.Key=cipherKey;
                aes.GenerateIV();
                byte[] payload;
                using(var c=aes.CreateEncryptor()) payload=c.TransformFinalBlock(plain,0,plain.Length);
                var buffer=new byte[16+payload.Length+32];
                Buffer.BlockCopy(aes.IV,0,buffer,0,16);
                Buffer.BlockCopy(payload,0,buffer,16,payload.Length);
                var tag=mac.ComputeHash(buffer,0,buffer.Length-32);
                Buffer.BlockCopy(tag,0,buffer,buffer.Length-32,32);
                return buffer;
            }
        }

        Snapshot Decode(byte[] data)
        {
            if(data.Length<64 || data.Length%16!=0) throw new InvalidDataException("Incomplete campaign save");
            using(var mac=new HMACSHA256(macKey))
            using(var aes=Aes.Create())
            {
                byte[] tag=mac.ComputeHash(data,0,data.Length-32);
                int diff=0;
                for(int i=0;i<tag.Length;i++) diff|=tag[i]^data[data.Length-32+i];
                if(diff!=0) throw new InvalidDataException("Campaign save authentication failed");
                byte[] iv=new byte[16];
                Buffer.BlockCopy(data,0,iv,0,16);
                using(var d=aes.CreateDecryptor(cipherKey,iv))
                {
                    byte[] plain=d.TransformFinalBlock(data,16,data.Length-48);
                    var state=JsonUtility.FromJson<Snapshot>(Encoding.UTF8.GetString(plain));
                    if(state==null || state.schema!=1 || state.skill==null || state.writes==null ||
                        string.IsNullOrEmpty(state.transaction)) throw new InvalidDataException("Invalid campaign snapshot");
                    state.skill.Normalize();
                    if(state.special==null) state.special=new SpecialChallenge();
                    if(state.round==null || state.round.actions==null) state.round=new CampaignRound();
                    return state;
                }
            }
        }
    }
}
