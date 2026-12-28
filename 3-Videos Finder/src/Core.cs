using System;
using System.IO;
using System.Net;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Map=System.Collections.Generic.Dictionary<string,object>;

namespace Finder {
public class Options {
 public string Query, Dan, Comment, Order;
 public int Limit, Parts, Pages;
 public int Minimum=1;
 public bool All, UseDan, UseComment;
 public static string[] Words(string value) {
  return Regex.Split(value??"", @"[,，；;\r\n、]+").Select(x=>x.Trim()).Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 }
 public string[] Queries {get{return Words(Query);}}
 public string[] DM {get{return Words(Dan);}}
 public string[] Replies {get{return Words(String.IsNullOrWhiteSpace(Comment)?Dan:Comment);}}
 public void Validate() {
  if(Minimum<1)throw new Exception("最小匹配数必须是大于 0 的整数。");
  if(Queries.Length==0 || Queries.Length>50) throw new Exception("请填写 1–50 个视频关键词或 BV 号。");
  if(!UseDan&&!UseComment)throw new Exception("请至少勾选弹幕或评论。");
  if((UseDan&&DM.Length==0)||(UseComment&&Replies.Length==0)) throw new Exception("请填写要匹配的内容关键词。");
  if(Limit<1||Limit>1000||Parts<0||Parts>1000||Pages<1||Pages>100)throw new Exception("请输入有效范围内的整数。");
 }
 public string Match(string text,string[] words) {
  var hits=words.Where(w=>text.IndexOf(w,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
  return All&&hits.Length<words.Length ? "" : String.Join("、",hits);
 }
}
public class Video {
 public string Id,Title,Author;
 public string Url{get{return "https://www.bilibili.com/video/"+Id+"/";}}
}
public class Hit {
 public string Kind {get;set;}
 public string Place {get;set;}
 public string Content {get;set;}
 public string Word {get;set;}
 public string Link {get;set;}
}
public class Scan {
 public string RunId;
 [ScriptIgnore] public int ScanIndex {get;set;}
 string stored,preview;
 int savedCount,savedDanHits,savedCommentHits;
 public int Total {get{return stored==null?Hits.Count:savedCount;}}
 [ScriptIgnore] public int DanHits {get{return stored==null?Hits.Count(h=>h.Kind=="弹幕"):savedDanHits;}}
 [ScriptIgnore] public int CommentHits {get{return stored==null?Hits.Count(h=>h.Kind=="评论"||h.Kind=="楼中楼"):savedCommentHits;}}
 public void Compact(string file){
  if(stored!=null)return;
  preview=Preview;
  savedCount=Hits.Count;
  savedDanHits=DanHits;
  savedCommentHits=CommentHits;
  stored=file;
  Hits=null;
 }
 public List<Hit> Details(){
  if(stored==null)return Hits;
  var record=Helpers.Read<Scan>(stored);
  if(record.RunId!=RunId)throw new InvalidDataException("该视频已被新任务替换。");
  return record.Hits;
 }
 public Video V;
 public int Dan, Comments;
 public string Trouble="", Coverage="";
 public List<Hit> Hits=new List<Hit>();
 public string Title {get{return V.Title;}}
 public string Author {get{return V.Author+"   ·   "+V.Id;}}
 [ScriptIgnore] public int Minimum=1;
 [ScriptIgnore] public bool Qualified {get{return Total>=Minimum;}}
 public string Count {get{return Total+(Qualified?" 条命中":" 条匹配 · 未达标");}}
 public string Totals {get{return "已读弹幕 "+Dan.ToString("N0")+"   /   已读评论 "+Comments.ToString("N0");}}
 public string Info {get{return (Trouble.Length>0?"未完整读取  "+Trouble+"   ":"")+Coverage;}}
 public string Preview {get{
  if(stored!=null)return preview;
  if(Hits.Count==0)return Info;
  var h=Hits[0];int i=h.Content.IndexOf(h.Word.Split('、')[0],StringComparison.OrdinalIgnoreCase);
  return h.Kind+"  ·  "+h.Place+"     "+(i>20?"…":"")+h.Content.Substring(Math.Max(0,i-20)).Replace("\n"," ").Replace("\r"," ");
 }}
}
public class Job {
 public string RunId=Guid.NewGuid().ToString("N");
 public Options Opt;
 public List<Video> Queue=new List<Video>();
 public int Term=0,Page=1,Collected=0;
 public int EmptyTerms;
}
public static class Helpers {
 public static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=64*1024*1024};}
 public static string Str(this Map m,string key) {object x;return m!=null && m.TryGetValue(key,out x) && x!=null ? x.ToString():"";}
 public static Map Sub(this Map m,string key){object x;return m!=null&&m.TryGetValue(key,out x)?x as Map:null;}
 public static IEnumerable<Map> List(this Map m,string key) {
  object x;if(m!=null&&m.TryGetValue(key,out x)&&x is System.Collections.IEnumerable)return ((System.Collections.IEnumerable)x).OfType<Map>();
  return Enumerable.Empty<Map>();
 }
 public static int Int(this Map m,string key){int v;return int.TryParse(m.Str(key),out v)?v:0;}
 public static bool BV(string s){return Regex.IsMatch(s??"",@"^BV[A-Za-z0-9]{10}$");}
 public static void Save(string path,object value) {
  File.WriteAllText(path+".new",Json().Serialize(value),new UTF8Encoding(false));
  if(File.Exists(path)) File.Replace(path+".new",path,null);
  else File.Move(path+".new",path);
 }
 public static T Read<T>(string path){return Json().Deserialize<T>(File.ReadAllText(path));}
 public static string CsvCell(string value) {
  value=value??"";
  if(Regex.IsMatch(value,@"^\s*[=+\-@＝＋－＠]") || value.StartsWith("\t")||value.StartsWith("\r"))value="'"+value;
  return "\""+value.Replace("\"","\"\"")+"\"";
 }
 public static void Export(string path,IEnumerable<Scan> scans,bool log) {
  using(var w=new StreamWriter(path,false,new UTF8Encoding(true))) {
   w.WriteLine(log?"标题,BV号,UP主,读取弹幕,读取评论,匹配条数,最小匹配数,是否命中,范围,异常,链接,弹幕匹配数,评论匹配数":"标题,BV号,UP主,来源,位置,关键词,内容,链接,视频弹幕匹配数,视频评论匹配数");
   foreach(var s in scans) {
    string dm=s.DanHits.ToString(),comments=s.CommentHits.ToString();
    if(log)w.WriteLine(String.Join(",",new[]{s.Title,s.V.Id,s.V.Author,s.Dan.ToString(),s.Comments.ToString(),s.Total.ToString(),s.Minimum.ToString(),s.Qualified?"是":"否",s.Coverage,s.Trouble,s.V.Url,dm,comments}.Select(CsvCell)));
    else if(s.Qualified)foreach(var h in s.Details())w.WriteLine(String.Join(",",new[]{s.Title,s.V.Id,s.V.Author,h.Kind,h.Place,h.Word,h.Content,h.Link,dm,comments}.Select(CsvCell)));
   }
  }
 }
}
public class Halt:Exception {public Halt(string msg):base(msg){}}
public class LoginExpired:Halt {public LoginExpired():base("B 站登录已失效，请重新登录后继续。"){}}
public class Service {
 public CookieContainer Cookies=new CookieContainer();
 public CancellationToken Token;
 public Action<string> Status;
 public const string Base="https://api.bilibili.com";
 DateTime next;
 bool ready;
 public bool Logged;
 public virtual byte[] Fetch(string url) {
  for(int attempt=0;;attempt++) {
   var delay=(int)Math.Max(0,(next-DateTime.UtcNow).TotalMilliseconds);
   if(delay>0)Token.WaitHandle.WaitOne(delay);
   Token.ThrowIfCancellationRequested();
   var r=(HttpWebRequest)WebRequest.Create(url);
   r.CookieContainer=Cookies;
   r.UserAgent="Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/136.0.0.0 Safari/537.36";
   r.Referer="https://www.bilibili.com/";
   r.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
   r.Timeout=16000;r.ReadWriteTimeout=16000;r.AllowAutoRedirect=false;
   next=DateTime.UtcNow.AddMilliseconds(1400);
   try {
    using(Token.Register(()=>r.Abort()))
    using(var res=(HttpWebResponse)r.GetResponse())
    using(var stream=res.GetResponseStream())
    using(var buffer=new MemoryStream()){
     if((int)res.StatusCode>=300)throw new Halt("请求被重定向，请检查网络和登录状态。");
     byte[] data=new byte[32768];int n;
     while((n=stream.Read(data,0,data.Length))>0) {
      Token.ThrowIfCancellationRequested();buffer.Write(data,0,n);
      if(buffer.Length>32*1024*1024)throw new InvalidDataException("返回内容过大");
     }
     return buffer.ToArray();
    }
   }catch(WebException ex) {
    Token.ThrowIfCancellationRequested();
    var res=ex.Response as HttpWebResponse;
    int code=res==null?0:(int)res.StatusCode;if(res!=null)res.Close();
    if(code==403||code==412||code==429||code==401)throw new Halt("B 站限制了访问（HTTP "+code+"），请稍后继续。");
    if(code==404)throw new InvalidDataException("内容不可用（404）");
    if(attempt>0)throw new Halt("网络请求失败（"+(code==0?ex.Status.ToString():code.ToString())+"），请检查网络后继续。");
    next=DateTime.UtcNow.AddSeconds(4);
   }
  }
 }
 public virtual void Close(){}
 public virtual void Start() {
  if(!ready){Fetch("https://www.bilibili.com/");ready=true;}
 }
 public Map Api(string path) {
  string raw=Encoding.UTF8.GetString(Fetch(Base+path)).TrimStart('\ufeff',' ','\n','\r');
  if(!raw.StartsWith("{"))throw new Halt("接口未返回预期数据，请稍后再试。");
  var root=Helpers.Json().Deserialize<Map>(raw);
  var code=root.Str("code");
  if(code=="0" && root.Sub("data")!=null)return root.Sub("data");
  if(Logged&&code=="-101")throw new LoginExpired();
  if(new[]{"-352","-412","-403","-101","-509","-799","-866","-401","-400","-351","-625","-102"}.Contains(code))
    throw new Halt("B 站提示 "+code+" "+root.Str("message")+"，请稍后继续或检查登录。");
  throw new InvalidDataException("接口 "+code+" "+root.Str("message"));
 }
 public void More(Job j) {
  var o=j.Opt;string term=o.Queries[j.Term];
  var bv=Regex.Match(term,@"^(?:https?://(?:www\.)?bilibili\.com/video/)?(BV[A-Za-z0-9]{10})(?:[/?#].*)?$",RegexOptions.IgnoreCase);
  List<Video> list=new List<Video>();bool last=true;
  if(bv.Success) {
   string id="BV"+bv.Groups[1].Value.Substring(2);
   list.Add(new Video{Id=id,Title=id,Author=""});
  }else {
   var d=Api("/x/web-interface/search/type?search_type=video&keyword="+Uri.EscapeDataString(term)+"&order="+o.Order+"&page="+j.Page);
   if(!d.ContainsKey("result")&&!d.ContainsKey("numResults"))throw new Halt("视频搜索没有返回结果字段，请稍后继续。");
   foreach(var v in d.List("result")) {
    if(!Helpers.BV(v.Str("bvid")))continue;
    list.Add(new Video{Id=v.Str("bvid"),Title=WebUtility.HtmlDecode(Regex.Replace(v.Str("title"),"<[^>]+>","")),Author=v.Str("author")});
   }
   last=list.Count==0||j.Page>=Math.Min(50,d.Int("numPages"));
  }
  var ids=new HashSet<string>(j.Queue.Select(x=>x.Id));
  foreach(var v in list.Take(o.Limit-j.Collected)){j.Collected++;if(ids.Add(v.Id))j.Queue.Add(v);}
  if(last||j.Collected>=o.Limit){if(j.Collected==0)j.EmptyTerms++;j.Term++;j.Collected=0;j.Page=1;}
  else j.Page++;
 }
 public void ParseDan(byte[] data,Scan scan,Options o,int part){
  var words=o.DM;
  var cfg=new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,CheckCharacters=false};
  XDocument doc;
  using(var rd=XmlReader.Create(new MemoryStream(data),cfg))doc=XDocument.Load(rd);
  if(doc.Root==null||doc.Root.Name!="i")throw new InvalidDataException("弹幕格式异常");
  foreach(var d in doc.Root.Elements("d")){
   scan.Dan++;string word=o.Match(d.Value,words);
   if(word.Length==0)continue;
   double t;double.TryParse(((string)d.Attribute("p")??"").Split(',')[0],NumberStyles.Float,CultureInfo.InvariantCulture,out t);
   int sec=Math.Max(0,(int)t);
   scan.Hits.Add(new Hit{Content=d.Value,Word=word,Kind="弹幕",Place="P"+part+"  "+(sec/60).ToString("00")+":"+(sec%60).ToString("00"),Link=scan.V.Url+"?p="+part+"&t="+sec});
  }
 }
 public void AddComment(Scan s,Options o,Map item,HashSet<string> seen,bool child) {
  if(item==null)return;
  string id=item.Str("rpid");
  if(!Regex.IsMatch(id,@"^\d+$")||!seen.Add(id))return;
  string text=item.Sub("content").Str("message");
  if(text.Length>0){
   s.Comments++;
   string word=o.Match(text,o.Replies);
   if(word.Length>0)s.Hits.Add(new Hit{Content=text,Word=word,Kind=child?"楼中楼":"评论",Place="回复 "+id,Link=s.V.Url+"#reply"+id});
  }
  if(!child)foreach(var reply in item.List("replies"))AddComment(s,o,reply,seen,true);
 }
 public void Comments(Scan s,Options o,string aid){
  var seen=new HashSet<string>();int pages=0;
  for(int p=1;p<=o.Pages;p++){
   Status("读取评论  ·  第 "+p+" 页");
   var d=Api("/x/v2/reply?type=1&oid="+aid+"&sort=2&pn="+p+"&ps=20");
   if(!d.ContainsKey("replies")||d.Sub("page")==null)throw new InvalidDataException("评论格式异常");
   int before=seen.Count;
   AddComment(s,o,d.Sub("upper").Sub("top"),seen,false);
   AddComment(s,o,d.Sub("top").Sub("upper"),seen,false);
   var roots=d.List("replies").ToList();
   foreach(var r in roots)AddComment(s,o,r,seen,false);
   if(seen.Count==before)break;
   pages++;
   if(roots.Count<20||p*20>=d.Sub("page").Int("count"))break;
  }
  s.Coverage+=(Logged?"登录":"游客")+"评论 "+pages+" 页（含随附回复）";
 }
 public Scan One(Video video,Options o) {
  var s=new Scan{V=video};
  Status("正在读取视频信息");
  Map info;
  try{info=Api("/x/web-interface/view?bvid="+video.Id);}
  catch(InvalidDataException e){s.Trouble=e.Message;return s;}
  if(info.Str("title")!="")video.Title=info.Str("title");
  video.Author=info.Sub("owner").Str("name");
  if(o.UseDan) {
   var parts=info.List("pages").ToList();
   int take=o.Parts==0?parts.Count:Math.Min(parts.Count,o.Parts);
   int done=0;
   if(take==0)s.Trouble="无分 P 数据 ";
   for(int i=0;i<take;i++){
    var part=parts[i];int n=part.Int("page");if(n<1)n=i+1;
    Status("读取弹幕  ·  P"+n+" / "+take);
    try{
     ParseDan(Fetch(Base+"/x/v1/dm/list.so?oid="+part.Str("cid")),s,o,n);
     done++;
    }catch(Exception e){
     if(!(e is XmlException||e is InvalidDataException))throw;
     if(s.Trouble.Length<120)s.Trouble+="P"+n+" 弹幕读取失败 ";
    }
   }
   s.Coverage="弹幕 "+done+"/"+parts.Count+" P   ";
  }
  if(o.UseComment){
   try{Comments(s,o,info.Str("aid"));}
   catch(InvalidDataException e){s.Trouble+="评论 "+e.Message;}
  }
  return s;
 }
}
}
