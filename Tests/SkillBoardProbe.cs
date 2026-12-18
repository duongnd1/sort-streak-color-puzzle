#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
namespace SortStreak
{
    public sealed partial class GameScreen
    {
        public static void ProbeSkillBoards()
        {
            if(Application.productName!="RankProbe" || Application.companyName!="SortStreakQA")
                throw new Exception("Requires isolated RankProbe project.");
            var catalog=new SkillBoardCatalog();
            var rows=File.ReadAllLines("WorldVariants.csv");
            var seen=new HashSet<string>();
            AssertRank(SkillBoardCatalog.ParseKey("content_sg||level||1_10",out var first,out var last) &&
                first==1 && last==10 && !SkillBoardCatalog.ParseKey("content_sg||level||5_2",out _,out _) &&
                !SkillBoardCatalog.NeedsFetch(" Default ") && SkillBoardCatalog.NeedsFetch("new"),"patch key");
            int picks=0,solved=0;
            using(var results=new StreamWriter("SkillSolutions.tsv"))
            {
                for(int id=1;id<rows.Length;id++)
                {
                    var cells=rows[id].Split(',');
                    for(int lv=0;lv<=5;lv++)
                    {
                        var e=catalog.Resolve(id,lv);
                        AssertRank(e!=null && e.uid==cells[7+lv],"catalog "+id+" lv"+lv);
                        picks++;
                        string lower=null;
                        for(int t=lv-1;t>=0;t--) if(cells[7+t]!=e.uid){lower=cells[7+t];break;}
                        AssertRank(catalog.Downgrade(id,lv)?.uid==lower,"downgrade "+id);
                        for(int delta=1;delta<=2;delta++)
                        {
                            var up=catalog.Upgrade(id,lv,delta);
                            var explicitRow=catalog.Resolve(id,Math.Min(5,lv+delta),true);
                            AssertRank(up==(lv>0 && explicitRow!=null && explicitRow.uid!=e.uid ? explicitRow : null),"upgrade "+id);
                        }
                        var snap=catalog.BoardFor(e);
                        AssertRank(snap!=null,"missing "+e.uid);
                        if(!seen.Add(e.uid)) continue;
                        var board=VerifiedBoard.FromSnapshot(snap);
                        AssertRank(board.HasValidConfiguration(),"invalid "+id+" "+e.uid);
                        var status=board.Solve(100000,5000,out var path,out _);
                        var steps=new List<string>();
                        if(status==VerifiedSearchStatus.Solved)
                        {
                            foreach(var move in path)
                            {
                                AssertRank(board.Execute(move)==VerifiedMoveStatus.Applied,"invalid solution "+e.uid);
                                steps.Add(move.Source+","+move.StartIndex+","+move.Destination);
                            }
                            AssertRank(board.Won,"unfinished "+e.uid);
                            solved++;
                        }
                        results.WriteLine(e.uid+"\t"+status+"\t"+string.Join(";",steps));
                    }
                }
            }
            AssertRank(picks==750 && seen.Count==392,"coverage");
            Debug.Log("SKILL_BOARD_PASS picks="+picks+" valid="+seen.Count+" solved="+solved);
        }
    }
}
#endif
