using System;
using System.Web.Script.Serialization;
namespace StroDeck {
class ReleaseCheckTests {
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine(name+" passed");}
 static int Main(string[] args){
  string tag="v1.0.5",name="Stro-Deck-"+tag+".zip",prefix="https://github.com/yaiha997/Stro-Deck/releases/download/"+tag+"/",digest=new string('a',64);
  string json=new JavaScriptSerializer().Serialize(new{tag_name=tag,assets=new[]{new{name=name,browser_download_url=prefix+name,digest="sha256:"+digest},new{name="SHA256SUMS.txt",browser_download_url=prefix+"SHA256SUMS.txt",digest=""}}});
  ReleaseUpdate next=ReleaseUpdate.Parse(json,"1.0.4");
  Check(next!=null&&next.Tag==tag&&next.AssetDigest==digest,"Newer release with exact assets and digest");
  Check(ReleaseUpdate.Parse(json,"1.0.5")==null,"Same version ignored");
  Check(ReleaseUpdate.Parse(json,"1.0.6")==null,"Downgrade ignored");
  try{ReleaseUpdate.Parse(json.Replace("https://github.com/","https://example.invalid/"),"1.0.4");throw new Exception("Untrusted URL accepted");}catch(System.IO.InvalidDataException){Console.WriteLine("Untrusted URL rejected");}
  if(args.Length>0&&args[0]=="--live")try{ReleaseUpdate actual=ReleaseUpdate.Check();Console.WriteLine(actual==null?"Live GitHub check: no newer stable release":"Live GitHub check: "+actual.Tag);}catch(Exception ex){Console.WriteLine("Live check unavailable: "+ex.GetType().Name);return 2;}
  return 0;
 }
}}
