using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using XRL;
using XRL.Core;
using XRL.UI;
using XRL.World;
using ConsoleLib.Console;

namespace QudEvolutionBenchmark {
 // Presentation only: no serialized parts, timers, world objects, progression or
 // action writes. Both sequence maps are derived from the accepted asset ledger.
 public static class QebVisuals {
  sealed class Sequence {public string A,B,Color,Detail,Travel0,Travel1,Kind;public string[] Frames;public int BurstStages,BurstMS;}
  static readonly Dictionary<string,Sequence> sequences=new Dictionary<string,Sequence>();
  static bool attempted;
  static bool Allowed(Cell cell){return cell!=null&&cell.InActiveZone&&cell.IsVisible()&&Options.UseTextParticleVFX&&!Options.DisableTextAnimationEffects;}
  static bool Load(){
   if(attempted)return sequences.Count>0;
   attempted=true;
   try {
    var files=DataManager.GetXMLFilesWithRoot("qebVisuals");
    if(files.Count!=1)throw new InvalidOperationException("Exactly one visual catalog required");
    var doc=new XmlDocument();doc.Load(files[0].Path);
    if(doc.DocumentElement.GetAttribute("SchemaVersion")!="1")throw new InvalidOperationException("Unknown visual schema");
    var assets=new HashSet<string>();
    foreach(XmlElement e in doc.SelectNodes("/qebVisuals/sequence")){
     var s=new Sequence{A=e.GetAttribute("Frame0"),B=e.GetAttribute("Frame1"),Color=e.GetAttribute("Color"),Detail=e.GetAttribute("Detail"),Travel0=e.GetAttribute("Travel0"),Travel1=e.GetAttribute("Travel1"),Kind=e.GetAttribute("Kind")};
     var frames=new List<string>();for(int i=0;i<8&&e.HasAttribute("Frame"+i);i++)frames.Add(e.GetAttribute("Frame"+i));s.Frames=frames.ToArray();
     if(e.HasAttribute("BurstStages")){
      if(e.GetAttribute("Owner")!="qeb.a.fire.secondary"||e.GetAttribute("BurstStages")!="7"||e.GetAttribute("BurstFrameMS")!="70")throw new InvalidOperationException("Invalid bounded Furnace Pulse stages");
      s.BurstStages=7;s.BurstMS=70;
     }
     foreach(var path in s.Frames.Concat(new[]{s.Travel0,s.Travel1}))if(path!=""){
      if(!assets.Add(path))throw new InvalidOperationException("Duplicate visual asset: "+path);
      exTextureInfo info;if(!Kobold.SpriteManager.TryGetTextureInfo(path,out info)||info==null)throw new InvalidOperationException("Missing visual asset: "+path);
     }
     if(s.A==""||s.B==""||(s.Travel0=="")!=(s.Travel1==""))throw new InvalidOperationException("Incomplete visual frames");
     sequences.Add(e.GetAttribute("Owner"),s);
    }
    // Expected owners derive from the evolution catalog: every form and every
    // activated (non-menu) ability has exactly one sequence; nothing else does.
    var owners=new HashSet<string>(Catalog.Root.Element("forms").Elements("form").Select(f=>Catalog.S(f,"Id")));
    foreach(var a in Catalog.Root.Element("abilities").Elements("ability"))if(Catalog.S(a,"Type")!="menu")owners.Add(Catalog.S(a,"Id"));
    if(!owners.SetEquals(sequences.Keys))throw new InvalidOperationException("Incomplete visual catalog: "+sequences.Count+" sequences for "+owners.Count+" owners");
   }catch(Exception e){sequences.Clear();MetricsManager.LogInfo("QEB visuals disabled: "+e.Message);}
   return sequences.Count>0;
  }
  public static bool TryFrames(string owner,out string[] frames,out string color,out string detail){
   frames=null;color=detail=null;Sequence s;
   if(!Load()||!sequences.TryGetValue(owner,out s))return false;
   frames=s.Frames;color=s.Color;detail=s.Detail;return true;
  }
  public static void Animate(GameObject actor,string form,RenderEvent e){
   // v0.6.0 (Workstream A): the game's "Color your character's glyph based on health status" (Option@HPColor, default
   // Yes; GameObject.ComponentRender, VERIFIED_LOCAL) paints the player &Y white at FULL health with priority 5, after part
   // Render handlers. Monster art is mostly foreground, so a healthy Monster became a white silhouette. Holding the form's
   // own ColorString at priority 6 keeps its colours at full health only; every damage colour (priority 75-400), the
   // "always" variant (10000) and effect recolours still win. Player-controlled Monsters only; nothing is saved.
   if(e!=null&&!string.IsNullOrEmpty(e.ColorString)&&Options.HPColor&&!Options.AlwaysHPColor&&GameObject.Validate(actor)&&actor.IsPlayerControlled())e.ApplyColors(e.ColorString,6);
   // IsAlive is an organic-category query in this game build, not a death test.
   if(Options.DisableAllIdleTileAnimations||!GameObject.Validate(actor)||actor.IsInGraveyard()||actor.CurrentCell==null||!actor.CurrentCell.InActiveZone||!actor.IsVisible()||string.IsNullOrEmpty(form))return;
   var hp=actor.GetStat("Hitpoints");if(hp==null||hp.Value<=0||!Load())return;
   Sequence s;if(!sequences.TryGetValue(form,out s))return;
   // Preserve any earlier status/appearance overlay and the persisted base tile.
   if(actor.Render.Tile!=s.A||e.Tile!=s.A)return;
   // Installed2.0.211.56 uses integer1000/60=16ms per tick, not16.6667.
   // Two-frame forms alternate A/B exactly as before; v0.4.0 forms cycle all frames (~400ms each).
   if(s.Frames.Length<=2){e.Tile=XRLCore.GetCurrentFrameAtFPS(60,1f)%50<25?s.A:s.B;return;}
   e.Tile=s.Frames[(XRLCore.GetCurrentFrameAtFPS(60,1f)/25)%s.Frames.Length];
  }
  // v0.5.0 (K2, R8 H17): every cue is scheduled through QebFx and returns at once. No RenderDelay, no
  // particle-list snapshots, no capturing validity closures; damage has always resolved before a cue.
  static bool SourceOk(GameObject source,Cell cell){return source==null||(GameObject.Validate(source)&&!source.IsInGraveyard()&&source.Stat("Hitpoints")>0&&source.CurrentCell!=null&&source.CurrentCell.ParentZone==cell.ParentZone);}
  public static void Cue(string ability,Cell cell,GameObject source=null,GameObject target=null){
   if(!Allowed(cell)||!Load())return;
   Sequence s;if(!sequences.TryGetValue(ability,out s))return;
   if(!SourceOk(source,cell)||(target!=null&&(!GameObject.Validate(target)||target.IsInGraveyard()||target.CurrentCell!=cell)))return;
   try {
    if(s.BurstStages==7)Burst(s,cell,source);
    else {int t=QebFx.Open(source??(object)cell,2);QebFx.Blip(cell,s.A,s.Color,s.Detail,t,100);QebFx.Blip(cell,s.B,s.Color,s.Detail,t+100,100);}
   }catch(Exception e){MetricsManager.LogInfo("QEB visual cue skipped: "+e.Message);}
  }
  static void Burst(Sequence s,Cell origin,GameObject source){
   // Seven distinct spatial/color stages reuse the two owned flame masks, s.BurstMS apart.
   int t0=QebFx.Open(source??(object)origin,7*9);
   for(int stage=0;stage<7;stage++){
    string tile=(stage==2||stage>=5)?s.B:s.A;
    string color=stage==0||stage==4?"&W":stage==1||stage==3?"&Y":stage==6?"&r":"&R";
    string detail=stage==0||stage==4?"Y":stage==5?"r":stage==6?"K":"R";
    for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){
     bool center=x==0&&y==0,cardinal=(x==0)!=(y==0);
     bool paint=stage==0?center:stage==1?(center||cardinal):stage==2?!center:stage==3?(center||!cardinal):stage==4?true:stage==5?cardinal:center;
     if(!paint)continue;int cx=origin.X+x,cy=origin.Y+y;
     if(cx<0||cy<0||cx>=origin.ParentZone.Width||cy>=origin.ParentZone.Height)continue;
     var cell=origin.ParentZone.GetCell(cx,cy);
     if(Allowed(cell)&&(source==null||source.HasLOSTo(cell)))QebFx.Blip(cell,tile,color,detail,t0+stage*s.BurstMS,s.BurstMS);
    }
   }
  }
  public static void AttackCue(string ability,GameObject source,GameObject target,Cell origin,Cell destination){
   if(!Allowed(origin)||!Allowed(destination)||!Load())return;
   Sequence s;if(!sequences.TryGetValue(ability,out s))return;
   if(s.Travel0==""){Cue(ability,destination,source,target);return;}
   if(!GameObject.Validate(source)||!GameObject.Validate(target)||source.IsInGraveyard()||target.IsInGraveyard()||source.Stat("Hitpoints")<=0||source.CurrentCell!=origin||target.CurrentCell!=destination||origin.ParentZone!=destination.ParentZone||!source.IsVisible()||!target.IsVisible()||!source.HasLOSTo(destination))return;
   int x=origin.X,y=origin.Y,dx=Math.Abs(destination.X-x),dy=Math.Abs(destination.Y-y);
   if(Math.Max(dx,dy)>4)return;
   int sx=x<destination.X?1:-1,sy=y<destination.Y?1:-1,error=dx-dy,index=0;
   try{
    // Bresenham samples a bounded visual line (65 ms per step), then the two impact frames.
    int t=QebFx.Open(source,7);
    for(int step=0;step<5;step++){
     var cell=origin.ParentZone.GetCell(x,y);
     if(!Allowed(cell)||!source.HasLOSTo(cell)||(cell!=origin&&cell!=destination&&cell.IsSolidFor(source)))return;
     QebFx.Blip(cell,index++%2==0?s.Travel0:s.Travel1,s.Color,s.Detail,t,65);t+=65;
     if(x==destination.X&&y==destination.Y){QebFx.Blip(destination,s.A,s.Color,s.Detail,t,100);QebFx.Blip(destination,s.B,s.Color,s.Detail,t+100,100);return;}
     int twice=2*error;if(twice>-dy){error-=dy;x+=sx;}if(twice<dx){error+=dx;y+=sy;}
    }
   }catch(Exception e){MetricsManager.LogInfo("QEB projectile skipped: "+e.Message);}
  }
 }

 // v0.5.0 (K2) budgeted, non-blocking VFX scheduler. Native facts (VERIFIED_LOCAL, decompile
 // XRL.UI/ParticleManager.cs): Cell.TileParticleBlip(..., DelayMS) -> ParticleManager.AddTile appends to
 // TileParticles; Frame() counts DelayMS down in elapsed ms and Life down in 16 ms ticks only once the delay is
 // spent; Render's tile loop STOPS at the first particle whose DelayMS > 0. Hence every blip this scheduler
 // issues is appended in ascending absolute due time (one monotone horizon) and never more than MaxAheadMS
 // ahead, so a delayed blip holds back later particles (ours or another producer's) for at most that long.
 // Budgets: per owner per game turn (OwnerCap) and per turn overall (TurnCap). An owner over its budget is
 // thinned with a stride (degraded), never disabled; other owners keep their own budgets.
 public static class QebFx {
  public const int MaxAheadMS=640,TurnCap=600,OwnerCap=200,ParticleCeiling=1200,MaxStageCells=120;
  static readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
  static readonly Dictionary<object,int> owners=new Dictionary<object,int>();
  static long turn=long.MinValue,horizon;static int used;static object current;
  public static int Issued{get;private set;}
  public static int Dropped{get;private set;}
  public static int Degraded{get;private set;}
  public static bool Enabled{get{return Options.UseTextParticleVFX&&!Options.DisableTextAnimationEffects;}}
  static void Roll(){long now=XRLCore.CurrentTurn;if(now!=turn){turn=now;used=0;owners.Clear();}}
  // Opens a sequence for an owner: returns the base delay (ms from now) at which it may start, i.e. after
  // anything already queued, so sequences never interleave out of order.
  public static int Open(object owner,int want){
   Roll();current=owner;long now=clock.ElapsedMilliseconds;if(horizon<now)horizon=now;
   return (int)Math.Min(MaxAheadMS,horizon-now);
  }
  // Stride for an owner that wants `want` blips now: 1 when it fits, larger when thinned, 0 when spent.
  public static int Stride(object owner,int want){
   Roll();owner=owner??current;if(want<=0)return 1;int u;owners.TryGetValue(owner??(object)typeof(QebFx),out u);
   int room=Math.Min(OwnerCap-u,TurnCap-used);if(room<=0)return 0;
   // One stage may take at most half of what is left, so later phases (impact, resolve) still draw.
   int allow=Math.Max(1,room/2);if(want<=allow)return 1;Degraded++;return (want+allow-1)/allow;
  }
  static void Spend(object owner){object k=owner??(object)typeof(QebFx);int u;owners.TryGetValue(k,out u);owners[k]=u+1;used++;}
  // One delayed blip, life in ms. Refused when out of budget, out of the visible active zone, past the
  // horizon cap, or when the native particle list is already crowded.
  public static bool Blip(Cell c,string tile,string color,string detail,int delayMS,int lifeMS,object owner=null){
   if(c==null||string.IsNullOrEmpty(tile)||!Enabled||!c.InActiveZone||!c.IsVisible())return false;
   Roll();owner=owner??current;
   if(used>=TurnCap){Dropped++;return false;}
   int u;owners.TryGetValue(owner??(object)typeof(QebFx),out u);if(u>=OwnerCap){Dropped++;return false;}
   var m=The.ParticleManager;if(m==null||m.TileParticles.Count>=ParticleCeiling){Dropped++;return false;}
   long now=clock.ElapsedMilliseconds;if(horizon<now)horizon=now;
   long due=now+Math.Max(0,delayMS);if(due<horizon)due=horizon;
   if(due-now>MaxAheadMS){Dropped++;return false;}
   horizon=due;
   c.TileParticleBlip(tile,color,detail,Duration:Math.Max(1,lifeMS/16+1),DelayMS:due-now);
   Spend(owner);Issued++;return true;
  }
  // ---- stage helpers shared by the law and Apex presentations (no LINQ, no closures, no copies) ----
  // cells[i] for (i+offset)%every==0, optionally only roles in mask of `roles`, thinned by the owner stride.
  public static int Cells(object owner,List<Cell> cells,ApexShape roles,int mask,int offset,int every,string tile,string color,string detail,int at,int life){
   if(cells==null||cells.Count==0||!Enabled)return 0;if(every<1)every=1;
   int stride=Stride(owner,Math.Min(MaxStageCells,(cells.Count+every-1)/every));if(stride==0)return 0;
   int sel=0,n=0;
   for(int i=0;i<cells.Count&&n<MaxStageCells;i++){
    if((i+offset)%every!=0)continue;var c=cells[i];
    if(roles!=null&&mask!=0&&!roles.Is(c,mask))continue;
    if(sel++%stride!=0)continue;
    if(Blip(c,tile,color,detail,at,life,owner))n++;
   }
   return n;
  }
  // Cells whose distance from origin lies in (lo, hi] (lo < 0 includes the origin): one expansion wave.
  public static int Band(object owner,List<Cell> cells,Cell origin,int lo,int hi,string tile,string color,string detail,int at,int life){
   if(cells==null||origin==null||!Enabled)return 0;
   int stride=Stride(owner,Math.Min(MaxStageCells,Math.Max(1,cells.Count/3)));if(stride==0)return 0;
   int sel=0,n=0;
   for(int i=0;i<cells.Count&&n<MaxStageCells;i++){
    var c=cells[i];int d=ApexGeo.Dist(c,origin);if(d<=lo||d>hi)continue;
    if(sel++%stride!=0)continue;
    if(Blip(c,tile,color,detail,at,life,owner))n++;
   }
   return n;
  }
  public static int MaxDist(List<Cell> cells,Cell origin){int m=0;if(cells!=null&&origin!=null)for(int i=0;i<cells.Count;i++){int d=ApexGeo.Dist(cells[i],origin);if(d>m)m=d;}return m;}
  // Expansion in `count` waves from origin, `ms` apart; returns the time after the last wave.
  public static int Waves(object owner,List<Cell> cells,Cell origin,int count,string tile,string color,string detail,int at,int ms){
   int max=MaxDist(cells,origin),step=Math.Max(1,(max+count-1)/Math.Max(1,count));
   for(int i=0;i<count;i++){if(Band(owner,cells,origin,i==0?-1:i*step,(i+1)*step,tile,color,detail,at,ms)>0)at+=ms;}
   return at;
  }
  public static int Hits(object owner,List<GameObject> hit,string tile,string color,string detail,int at,int life){
   if(hit==null||!Enabled)return 0;int n=0;
   for(int i=0;i<hit.Count&&n<MaxStageCells;i++){var h=hit[i];if(GameObject.Validate(h)&&h.CurrentCell!=null&&Blip(h.CurrentCell,tile,color,detail,at,life,owner))n++;}
   return n;
  }
  // The cell and (optionally) its eight neighbours, without the native list allocation.
  public static int Around(object owner,Cell c,bool ring,string tile,string color,string detail,int at,int life){
   if(c==null||!Enabled)return 0;int n=Blip(c,tile,color,detail,at,life,owner)?1:0;if(!ring)return n;var z=c.ParentZone;
   for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++){if(dx==0&&dy==0)continue;var a=ApexGeo.At(z,c.X+dx,c.Y+dy);if(a!=null&&Blip(a,tile,color,detail,at,life,owner))n++;}
   return n;
  }
 }
}
