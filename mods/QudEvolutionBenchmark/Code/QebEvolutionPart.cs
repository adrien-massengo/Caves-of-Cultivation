using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Parts.Mutation;

namespace QudEvolutionBenchmark {
 // XmlDocument is in the game compiler reference set; System.Xml.Linq is not.
 public sealed class XElement {
  readonly XmlElement node;
  XElement(XmlElement node) {this.node=node;}
  public static XElement Of(XmlDocument doc) {return new XElement(doc.DocumentElement);}
  public string Attribute(string name) {return node.GetAttribute(name);}
  public int Int(string name) {return QebXml.Int(node,name);}
  public IEnumerable<XElement> Elements(string name) {foreach(XmlNode child in node.ChildNodes)if(child is XmlElement element && element.Name==name)yield return new XElement(element);}
  public XElement Element(string name) {return Elements(name).Single();}
  public override string ToString() {return node.OuterXml;}
 }
 public static class Catalog {
  static volatile XElement root;
  public static XElement Root { get { if(root==null) lock(QebXml.Gate) { if(root!=null) return root;
   // v0.5.4: publish the root only after it validated (a failed load never leaves a half-loaded catalog behind).
   var loaded=XElement.Of(QebXml.Evolution); string schema=(string)loaded.Attribute("SchemaVersion"); if(schema!="3"&&schema!="2") throw new InvalidOperationException("Unknown QEB catalog version "+schema+".");
   Validate(loaded);root=loaded;
  } return root; } }
  // v0.5.0: the catalog root may declare StarterCount (default 14, the historical
  // roster); M4 raises it to 22. Read from the loaded root, never from saved state.
  public const int DefaultStarterCount=14;
  static int starterCount;
  public static int StarterCount {get{var r=Root;return starterCount;}}
  static int DeclaredStarters(XElement root){string v=S(root,"StarterCount");int n;if(v=="")return DefaultStarterCount;if(!int.TryParse(v,out n)||n<1)throw new InvalidOperationException("Invalid QEB StarterCount "+v+".");return n;}
  static Dictionary<string,XElement> forms,edgesInto,mutations;
  static Dictionary<string,List<XElement>> edgesFrom;
  // Structural validation derived from the catalog's own relationships: StarterCount
  // fixed starters (each root may offer any number of primary branches), unique forms, one edge per non-root form from its parent, no
  // cross-lineage edges, contiguous ranks on every branch. v0.4.0: a Holy/Demonic
  // ascension path begins at rank 2 from a rank-1 primary form of the same lineage
  // (its Ancestry) and then continues on its own path through rank 5.
  static void Validate(XElement root) {
   var all=root.Element("forms").Elements("form").ToList();var byId=new Dictionary<string,XElement>();
   foreach(var f in all){if(byId.ContainsKey(S(f,"Id")))throw new InvalidOperationException("Duplicate QEB form.");byId[S(f,"Id")]=f;}
   int declared=DeclaredStarters(root);var roots=all.Where(f=>S(f,"Rank")=="0").ToList();if(roots.Count!=declared)throw new InvalidOperationException("Exactly "+declared+" QEB starters required (found "+roots.Count+").");
   var edges=root.Element("edges").Elements("edge").ToList();if(edges.Count!=all.Count-roots.Count)throw new InvalidOperationException("Incomplete QEB catalog.");
   var into=new Dictionary<string,XElement>();var from=new Dictionary<string,List<XElement>>();
   foreach(var e in edges){if(into.ContainsKey(S(e,"To")))throw new InvalidOperationException("Duplicate QEB edge.");into[S(e,"To")]=e;List<XElement> l;if(!from.TryGetValue(S(e,"From"),out l))from[S(e,"From")]=l=new List<XElement>();l.Add(e);}
   foreach(var f in all.Where(f=>S(f,"Rank")!="0")){
    XElement e,parent;if(!into.TryGetValue(S(f,"Id"),out e)||S(e,"From")!=S(f,"Parent")||!byId.TryGetValue(S(f,"Parent"),out parent))throw new InvalidOperationException("Broken QEB edge.");
    bool fork=Alignment(f)!="Primary"&&N(f,"Rank")==2;
    if(N(parent,"Rank")!=N(f,"Rank")-1||S(parent,"Starter")!=S(f,"Starter"))throw new InvalidOperationException("Broken QEB branch.");
    if(fork){if(S(parent,"Path")!=Ancestry(f)||Alignment(parent)!="Primary")throw new InvalidOperationException("Broken QEB ascension fork.");}
    else if(N(parent,"Rank")>0&&S(parent,"Path")!=S(f,"Path"))throw new InvalidOperationException("Broken QEB branch.");
    if(N(f,"Rank")>1&&!fork&&Ancestry(f)!=Ancestry(parent))throw new InvalidOperationException("Broken QEB ancestry.");
   }
   foreach(var path in all.Where(f=>S(f,"Rank")!="0").GroupBy(f=>S(f,"Path"))){
    var ranks=path.Select(f=>N(f,"Rank")).OrderBy(x=>x).ToArray();
    bool ascension=path.All(f=>Alignment(f)!="Primary");
    if(!ranks.SequenceEqual(ascension?new[]{2,3,4,5}:new[]{1,2,3,4,5}))throw new InvalidOperationException("Incomplete QEB branch.");
   }
   // A ranked form offers at most Continue + Holy + Demonic.
   foreach(var kv in from)if(kv.Value.Count>3&&N(byId[kv.Key],"Rank")>0)throw new InvalidOperationException("Too many QEB successors.");
   var organs=new Dictionary<string,XElement>();foreach(var m in root.Element("mutations").Elements("mutation"))organs[S(m,"Id")]=m;
   forms=byId;edgesInto=into;edgesFrom=from;starterCount=declared;mutations=organs;
   // v0.5.4: the permanent attribute progression table and every edge's plan are validated with the graph.
   Progression.Load(root,byId,edges);
  }
  // Historical forms predate these attributes: they are Primary and their ancestry is
  // their own path (derived from the form id through the catalog, never saved state).
  public static string Alignment(XElement f){string a=S(f,"Alignment");return a==""?"Primary":a;}
  public static string Ancestry(XElement f){string a=S(f,"Ancestry");return a!=""?a:S(f,"Path");}
  public static string S(XElement e,string k) {return (string)e.Attribute(k)??"";}
  public static int N(XElement e,string k) {return e.Int(k);}
  public static XElement Form(string id) {var r=Root;XElement f;if(id==null||!forms.TryGetValue(id,out f))throw new InvalidOperationException("Unknown QEB form "+id);return f;}
  public static bool HasForm(string id) {var r=Root;return id!=null&&forms.ContainsKey(id);}
  public static XElement Mutation(string id) {var r=Root;XElement m;if(id==null||!mutations.TryGetValue(id,out m))throw new InvalidOperationException("Unknown QEB mutation "+id);return m;}
  public static XElement Edge(string to) {var r=Root;XElement e;return to!=null&&edgesInto.TryGetValue(to,out e)?e:null;}
  public static List<XElement> EdgesFrom(string form) {var r=Root;List<XElement> l;return form!=null&&edgesFrom.TryGetValue(form,out l)?l:new List<XElement>();}
  // Commitment label shown on every successor: Continue / Holy / Demonic / primary choice.
  public static string ChoiceLabel(XElement edge) {
   var to=Form(S(edge,"To"));string a=Alignment(to);
   if(a=="Holy"&&N(to,"Rank")==2)return "HOLY ascension";if(a=="Demonic"&&N(to,"Rank")==2)return "DEMONIC ascension";
   if(N(to,"Rank")>1)return "Continue";return "Primary branch";
  }
 }
 // ---------------- v0.5.4 permanent attribute progression (docs/v054_cultivation_release/ATTRIBUTE_PROGRESSION.md) ----------------
 // Every successful evolution permanently raises all six core attributes (BaseValue). Per edge, with the floors of the
 // destination rank from the catalogue's <progression> table: secondary = max(catalogue gain, secondary floor);
 // main = max(catalogue gain, main floor, largest secondary + 1). Main attribute = the edge's optional MainAttribute,
 // else its gate Stat. The catalogue gain (destination minus source form value) is never added twice: the plan
 // REPLACES the historical AttributeDelta for these six attributes. Plans are derived from the catalogue only (never
 // saved state), validated for all edges at load, and are the single source for Evolve, the popup preview and the
 // native Evolution page.
 public sealed class AttributePlan {
  public string Edge,From,To,Main,Source;
  public int Rank,MainFloor,SecondaryFloor;
  public int[] CatalogGain,Gain;   // indexed like Progression.Attributes
  public int GainOf(string stat){int i=Array.IndexOf(Progression.Attributes,stat);return i<0?0:Gain[i];}
  public int CatalogGainOf(string stat){int i=Array.IndexOf(Progression.Attributes,stat);return i<0?0:CatalogGain[i];}
  public int Total {get{return Gain.Sum();}}
 }
 public static class Progression {
  public static readonly string[] Attributes={"Strength","Agility","Toughness","Intelligence","Willpower","Ego"};
  public const int MaxRank=5;
  static int[] mainFloor,secondaryFloor;
  static Dictionary<string,AttributePlan> plans;
  public static bool IsAttribute(string stat){return Array.IndexOf(Attributes,stat)>=0;}
  public static int MainFloor(int rank){var r=Catalog.Root;return mainFloor[rank];}
  public static int SecondaryFloor(int rank){var r=Catalog.Root;return secondaryFloor[rank];}
  public static AttributePlan Plan(XElement edge) {
   var r=Catalog.Root;AttributePlan plan;
   if(plans==null)throw new InvalidOperationException("QEB attribute progression table not loaded.");
   if(edge==null||!plans.TryGetValue(Catalog.S(edge,"Id"),out plan))throw new InvalidOperationException("No QEB attribute plan for edge "+(edge==null?"(none)":Catalog.S(edge,"Id"))+".");
   return plan;
  }
  // The plan of the edge INTO a form (null for a starter).
  public static AttributePlan PlanInto(string formId){var e=Catalog.Edge(formId);return e==null?null:Plan(e);}
  // Invariants every plan must satisfy: all six rise, none below its catalogue gain or floor, main strictly the largest.
  public static string Violation(AttributePlan p) {
   if(p==null||p.Gain==null||p.CatalogGain==null||p.Gain.Length!=Attributes.Length||p.CatalogGain.Length!=Attributes.Length)return "incomplete plan";
   int mi=Array.IndexOf(Attributes,p.Main);if(mi<0)return "main attribute "+p.Main+" is not a core attribute";
   for(int i=0;i<Attributes.Length;i++){
    if(p.Gain[i]<1)return Attributes[i]+" does not rise";
    if(p.Gain[i]<p.CatalogGain[i])return Attributes[i]+" below its catalogue gain";
    if(i==mi?p.Gain[i]<p.MainFloor:p.Gain[i]<p.SecondaryFloor)return Attributes[i]+" below its floor";
    if(i!=mi&&p.Gain[i]>=p.Gain[mi])return "main attribute "+p.Main+" is not strictly the largest gain";
   }
   return null;
  }
  static int Value(XElement form,string stat){
   var s=form.Elements("stat").Where(x=>Catalog.S(x,"Name")==stat).ToList();
   if(s.Count!=1)throw new InvalidOperationException("QEB form "+Catalog.S(form,"Id")+" must list "+stat+" exactly once.");
   return Catalog.N(s[0],"Value");
  }
  static int Int(XElement e,string k){int v;if(!int.TryParse(Catalog.S(e,k),out v))throw new InvalidOperationException("QEB progression "+k+" is not a number.");return v;}
  internal static void Load(XElement root,Dictionary<string,XElement> forms,List<XElement> edges) {
   var tables=root.Elements("progression").ToList();
   if(tables.Count!=1)throw new InvalidOperationException("Exactly one QEB progression table required (found "+tables.Count+").");
   var t=tables[0];
   if(Catalog.S(t,"Schema")!="1")throw new InvalidOperationException("Unknown QEB progression schema "+Catalog.S(t,"Schema")+".");
   if(Catalog.S(t,"Attributes")!=string.Join(",",Attributes))throw new InvalidOperationException("QEB progression must list the six core attributes in order.");
   var main=new int[MaxRank+1];var secondary=new int[MaxRank+1];
   foreach(var f in t.Elements("floor")){
    int rank=Int(f,"Rank"),m=Int(f,"Main"),s=Int(f,"Secondary");
    if(rank<1||rank>MaxRank||main[rank]!=0)throw new InvalidOperationException("QEB progression floor rank "+rank+" invalid or repeated.");
    // Authorized envelope: main 2-4, secondary 1-2, main strictly above secondary.
    if(s<1||s>2||m<2||m>4||m<=s)throw new InvalidOperationException("QEB progression floor for rank "+rank+" outside main 2-4 > secondary 1-2.");
    main[rank]=m;secondary[rank]=s;
   }
   for(int rank=1;rank<=MaxRank;rank++)if(main[rank]==0)throw new InvalidOperationException("QEB progression floor missing for rank "+rank+".");
   var built=new Dictionary<string,AttributePlan>();
   foreach(var e in edges) {
    XElement from,to;
    if(!forms.TryGetValue(Catalog.S(e,"From"),out from)||!forms.TryGetValue(Catalog.S(e,"To"),out to))throw new InvalidOperationException("Broken QEB edge.");
    int rank=Catalog.N(to,"Rank");if(rank<1||rank>MaxRank)throw new InvalidOperationException("QEB edge rank out of range: "+Catalog.S(e,"Id"));
    string gate=Catalog.S(e,"Stat"),over=Catalog.S(e,"MainAttribute");
    if(!IsAttribute(gate))throw new InvalidOperationException("QEB edge gate stat is not a core attribute: "+Catalog.S(e,"Id"));
    if(over!=""&&!IsAttribute(over))throw new InvalidOperationException("QEB edge MainAttribute is not a core attribute: "+Catalog.S(e,"Id"));
    string mainStat=over!=""?over:gate;int mi=Array.IndexOf(Attributes,mainStat);
    var cat=new int[Attributes.Length];var gain=new int[Attributes.Length];int largest=0;
    for(int i=0;i<Attributes.Length;i++){
     cat[i]=Value(to,Attributes[i])-Value(from,Attributes[i]);
     if(i!=mi){gain[i]=Math.Max(cat[i],secondary[rank]);largest=Math.Max(largest,gain[i]);}
    }
    gain[mi]=Math.Max(cat[mi],Math.Max(main[rank],largest+1));
    var plan=new AttributePlan{Edge=Catalog.S(e,"Id"),From=Catalog.S(e,"From"),To=Catalog.S(e,"To"),Main=mainStat,Source=over!=""?"MainAttribute":"gate Stat",
     Rank=rank,MainFloor=main[rank],SecondaryFloor=secondary[rank],CatalogGain=cat,Gain=gain};
    string why=Violation(plan);if(why!=null)throw new InvalidOperationException("QEB attribute plan "+plan.Edge+": "+why+".");
    if(built.ContainsKey(plan.Edge))throw new InvalidOperationException("Duplicate QEB edge id "+plan.Edge+".");
    built[plan.Edge]=plan;
   }
   mainFloor=main;secondaryFloor=secondary;plans=built;
  }
 }
}
namespace XRL.World.Parts {
 using QudEvolutionBenchmark;
 [Serializable]
 public partial class QebEvolutionPart : IPart {
  public string Starter;
  public string FormId;
  public int StateSchema=1;
  public int Revision,HighestRewardedLevel=1,TrainedLevel;
  public int RestTurns;
  public int OrganPoints, OrganAwardedThrough=1, OrganSchema;
  public string Journal="",RecoveryError="";
  public Guid EvolveAbility=Guid.Empty;
  // Keep the historical serialized field. Migration is rechecked after every load.
  [NonSerialized] ActivatedAbilities cleanedAbilities;
  [NonSerialized] bool busy,clampingMP,menuOpen;
  public override bool Render(RenderEvent E) {QebVisuals.Animate(ParentObject,FormId,E);return base.Render(E);}
  // Derived from the saved form id through the catalog; never separately serialized.
  // During a transaction organs resolve their stage against the destination form.
  [NonSerialized] string pendingForm;
  string EffectiveForm {get{return pendingForm??FormId;}}
  public string CurrentPath {get{try{return Catalog.S(Catalog.Form(EffectiveForm),"Path");}catch{return "";}}}
  public string CurrentAncestry {get{try{return Catalog.Ancestry(Catalog.Form(EffectiveForm));}catch{return "";}}}
  public string CurrentAlignment {get{try{return Catalog.Alignment(Catalog.Form(EffectiveForm));}catch{return "";}}}
  public override bool WantEvent(int ID,int Cascade) {
   return ID==AfterGameLoadedEvent.ID || ID==CommandEvent.ID || ID==GetLevelUpPointsEvent.ID || ID==EndTurnEvent.ID || ID==TookDamageEvent.ID || ID==AfterLevelGainedEvent.ID
#if !VERSION_1_0
    || ID==PooledEvent<GetWaterRitualReputationAmountEvent>.ID
#endif
    || base.WantEvent(ID,Cascade);
  }
  public override void Initialize() { base.Initialize(); if(string.IsNullOrEmpty(FormId)) { FormId=Starter; OrganSchema=1; OrganAwardedThrough=1; } Ready(); }
  bool ValidateStoredState() {
   if(OrganSchema!=1) {RecoveryError="Unsupported pre-OMP save; use a new character or restore version 0.1.0.";return false;}
   if(StateSchema!=1) {RecoveryError="Unsupported evolution state schema; restore a compatible save.";return false;}
   try {
    if(string.IsNullOrEmpty(FormId)||string.IsNullOrEmpty(Starter))throw new InvalidOperationException("Missing form or starter identifier.");
    var form=Catalog.Form(FormId);
    if(Catalog.N(Catalog.Form(Starter),"Rank")!=0 || Catalog.S(form,"Starter")!=Starter || Catalog.N(form,"Rank")!=Revision || ParentObject.GetIntProperty("QebRank")!=Revision)
     throw new InvalidOperationException("Corrupt evolution tuple; restore a prior save.");
   } catch(Exception ex) {RecoveryError="Invalid evolution state: "+ex.Message;return false;}
   return true;
  }
  // v0.5.0: no evolution transaction, journal or recovery pending (innate-weapon tempering gate).
  public bool TransactionIdle {get{return !busy&&Journal==""&&RecoveryError=="";}}
  void Ready() {
   // The spending lock applies even when an unsupported saved evolution state is frozen.
   ZeroMP();
   if(!ValidateStoredState())return;
   CleanupLegacyAbility();
   if(!TransactionIdle)return;
   // v0.5.0 retained mastery: one-time backfill for older saves (cheap no-op once current).
   QebMastery.Backfill(ParentObject);
   // v0.5.0 innate weapon: lazily attach to the original QEB player body (no-op once present).
   try {QebInnateWeapon.Ensure(ParentObject);} catch(Exception ex) {MetricsManager.LogInfo("QEB innate weapon attach skipped: "+ex.Message);}
  }
  bool LegacyEntry(ActivatedAbilities abilities,Guid id,ActivatedAbilityEntry entry) {
   return entry!=null && id==entry.ID && entry.Command=="qeb.cmd.evolve" && entry.DisplayName=="Evolve / Monster Training" && entry.Class=="Monster" && entry.Abilities==abilities && ParentObject.GetActivatedAbility(id)==entry;
  }
  void CleanupLegacyAbility() {
   var p=ParentObject;
   if(!ActorAvailable(p)||!p.IsPlayer()||!p.IsOriginalPlayerBody()||p.GetGenotype()!="qeb.genotype.monster"||Journal!=""||RecoveryError!="")return;
   var abilities=p.GetPart<ActivatedAbilities>();
   if(abilities==null||abilities.ParentObject!=p||abilities.AbilityByGuid==null||cleanedAbilities==abilities)return;
   // Native public dictionary; snapshot before mutation. A reused serialized GUID
   // is never authority to remove its current occupant, even on an empty scan.
   var candidates=abilities.AbilityByGuid.Where(x=>x.Value!=null && x.Value.Command=="qeb.cmd.evolve").ToList();
   if(candidates.Any(x=>!LegacyEntry(abilities,x.Key,x.Value)))return;
   if(candidates.Count>1)MetricsManager.LogInfo("QEB legacy Evolution duplicates player="+p.ID+" count="+candidates.Count);
   foreach(var candidate in candidates) {
    if(!LegacyEntry(abilities,candidate.Key,candidate.Value))return;
    Guid verified=candidate.Key;
    // Use a local GUID: the native helper clears ref even when removal fails.
    if(!p.RemoveActivatedAbility(ref verified)||p.GetActivatedAbility(candidate.Key)!=null)return;
    MetricsManager.LogInfo("QEB legacy Evolution removed player="+p.ID+" guid="+candidate.Key);
   }
   EvolveAbility=Guid.Empty;
   cleanedAbilities=abilities;
  }
  // On load (not every turn: Ready also runs per player turn) a committed thermal form missing its part is repaired.
  public override bool HandleEvent(AfterGameLoadedEvent E) {Ready();if(TransactionIdle)EnsureThermal(ParentObject);if(ParentObject.IsPlayer())QudEvolutionBenchmark.QebEvoAnim.WarmUp();return base.HandleEvent(E);}
  static void EnsureThermal(GameObject o) {try {if(QudEvolutionBenchmark.QebThermal.Ensure(o))MetricsManager.LogInfo("QEB thermal part attached for "+o.GetPart<QebEvolutionPart>().FormId);var thermalPart=o.GetPart<QebElementalThermal>();if(thermalPart!=null)thermalPart.Resync();} catch(Exception ex) {MetricsManager.LogInfo("QEB thermal attach skipped: "+ex.Message);}}
  public override void ObjectLoaded() {
   base.ObjectLoaded(); busy=false;menuOpen=false;cleanedAbilities=null;
   if(!string.IsNullOrEmpty(Journal)) RecoveryError="Unfinished evolution journal. Return to a disposable pre-evolution save; do not overwrite it.";
   // Loaded MP must never be spendable before the first turn or menu command.
   ZeroMP();
   ValidateStoredState();
  }
  // MP events must remain guarded inside evolution and rollback callbacks too.
  void ZeroMP() { if(clampingMP) return; var mp=ParentObject.GetStat("MP"); if(mp!=null && mp.Value!=0) {clampingMP=true; try {mp.BaseValue=mp.Penalty-mp.Bonus;} finally {clampingMP=false;} } }
  public override bool HandleEvent(StatChangeEvent E) {if(E.Name=="MP") ZeroMP(); return base.HandleEvent(E);}
  // Monster level-up package. v0.5.5: E.SkillPoints is left exactly as the game computed it (native Leveler.RollSP, build
  // 2.0.211.58: subtype BaseSPGain "25" + (base Intelligence - 10) * 4, then GetLevelUpSkillPointsEvent), so Intelligence,
  // including permanent evolution gains, sets the reward of every legitimate level-up in every cultivation cycle. Up to
  // v0.5.4 this handler overwrote it with a flat 25 (0 on levels below HighestRewardedLevel). The other rewards are
  // unchanged: no mutation points, attribute bonus or rapid advancement; an attribute point every third level only on a
  // new lifetime level (HighestRewardedLevel).
  // v0.9.7: hit points are those of 2.0.211 (roll of the entry's BaseHPGain, 1-4, + Toughness modifier, at least 1), at
  // every level-up. From 2.0.213 on the game rolls from the progression table of the genotype, and Monster has none: the
  // number that arrives here is the modifier alone, so it is rolled here. Before, this handler overwrote them with a flat 2, and with 0 on levels climbed again after an evolution.
  // v0.6.1.5 (game 2.0.213): rewards are now Progression units collected into E.Stats/Mutations/Commands/IntProperties
  // (Leveler.LevelUp); the old fields are shims (AttributeBonus writes "All" while units use "Attributes",
  // RapidAdvancement is a no-op), and a Monster without its own progression falls back to True Kin's (SP 70,
  // +1 attributes every 6 levels). The package below restates the 2.0.211 result exactly: SP = roll of the
  // subtype/genotype BaseSPGain + (base Intelligence - 10) * 4 through GetLevelUpSkillPointsEvent; nothing else.
  public override bool HandleEvent(GetLevelUpPointsEvent E) {
   bool fresh=E.Level>HighestRewardedLevel;
#if VERSION_1_0
   E.MutationPoints=0; E.AttributeBonus=0; E.RapidAdvancement=0;
   E.AttributePoints=fresh&&E.Level%3==0?1:0;
#else
   int sp=E.GetStatValue("SP"),hp=E.GetStatValue("Hitpoints");
   var leveler=ParentObject.GetPart<Leveler>();
   if(leveler!=null) {leveler.GetEntryDice(out string hpDice,out string spDice,out _); hp=Math.Max(1,XRL.Rules.Stat.RollLevelupChoice(hpDice)+ParentObject.StatMod("Toughness")); sp=GetLevelUpSkillPointsEvent.GetFor(ParentObject,XRL.Rules.Stat.RollLevelupChoice(spDice)+(ParentObject.BaseStat("Intelligence")-10)*4);}
   E.Stats.Clear(); E.Mutations.Clear(); E.Commands.Clear(); E.IntProperties.Clear();
   E.SetStatValue("Hitpoints",hp); E.SetStatValue("SP",sp); E.SetStatValue("AP",fresh&&E.Level%3==0?1:0); E.SetStatValue("MP",0);
#endif
   return base.HandleEvent(E);
  }
  public override bool HandleEvent(AfterLevelGainedEvent E) {int level=ParentObject.Stat("Level"); if(!busy && Journal=="" && RecoveryError=="" && OrganSchema==1 && level>OrganAwardedThrough) { OrganPoints+=level-OrganAwardedThrough; OrganAwardedThrough=level; } HighestRewardedLevel=Math.Max(HighestRewardedLevel,level); ZeroMP(); if(TransactionIdle)QudEvolutionBenchmark.QebMonsterGuide.Grown(ParentObject,FormId,level); return base.HandleEvent(E);}
  public override bool HandleEvent(TookDamageEvent E) {RestTurns=0; return base.HandleEvent(E);}
  public override bool HandleEvent(EndTurnEvent E) {if(ParentObject.IsPlayer()) {QudEvolutionBenchmark.QebEvoAnim.WarmUp();Ready();QudEvolutionBenchmark.QebMonsterGuide.Begin(ParentObject);RestTurns=ParentObject.AreHostilesNearby()?0:Math.Min(10,RestTurns+1);} return base.HandleEvent(E);}
  public override bool HandleEvent(CommandEvent E) {if(E.Command=="qeb.cmd.evolve") {Menu();return false;} return base.HandleEvent(E);}
  public override void Register(GameObject Object,IEventRegistrar Registrar) {base.Register(Object,Registrar);Registrar.Register("qeb.cmd.evolve");Registrar.Register(StatChangeEvent.ID);} // a stat tells its changes to registered handlers only (Statistic.NotifyChange)
  public override bool FireEvent(Event E) {if(E.ID=="qeb.cmd.evolve") {Menu();return false;} return base.FireEvent(E);}
  // IsAlive describes biological classification in this build; check actual actor state.
  static bool ActorAvailable(GameObject actor) {return GameObject.Validate(actor) && !actor.IsInGraveyard() && actor.GetStat("Hitpoints")!=null && actor.GetStat("Hitpoints").Value>0;}
  sealed class Eligibility {
   public readonly List<string> Reasons=new List<string>(),Checks=new List<string>();
   public void Require(bool met,string reason,string detail="",string label=null){if(!met)Reasons.Add(reason);Checks.Add((met?"MET: ":"UNMET: ")+(label??reason)+detail);}
   public string Why {get{return string.Join("; ",Reasons);}}
  }
  string Gate(XElement edge) {return EvaluateEligibility(edge).Why;}
  Eligibility EvaluateEligibility(XElement edge) {
   var p=ParentObject; var result=new Eligibility();
   result.Require(!busy&&Journal=="","Evolution transaction or recovery pending",label:"Evolution state ready");
   result.Require(p.IsPlayer()&&p.IsOriginalPlayerBody()&&ActorAvailable(p),"Original living player body required");
   if(RecoveryError!="")result.Require(false,RecoveryError);
   result.Require(Catalog.S(edge,"From")==FormId,"Stale branch",label:"Destination follows current form");
   result.Require(p.Stat("Level")>=Catalog.N(edge,"Level"),"Level "+Catalog.S(edge,"Level")," (current "+p.Stat("Level")+")");
   string stat=Catalog.S(edge,"Stat");result.Require(p.GetStat(stat).BaseValue>=Catalog.N(edge,"Minimum"),stat+" "+Catalog.S(edge,"Minimum")," (base "+p.GetStat(stat).BaseValue+")");
   string skill=Catalog.S(edge,"Skill");if(skill!=""&&skill!="none")result.Require(p.HasSkill(skill),"Learn "+skill);
   var f=Catalog.Form(FormId);var mid=f.Elements("mutation").Select(x=>Catalog.S(x,"Id")).First(x=>x.EndsWith(".core"));
   result.Require(p.GetPart<Body>()!=null&&p.GetPart<Body>().Anatomy==Catalog.S(f,"Body"),"Evolution suspended while your anatomy differs from the current form",label:"Original form anatomy");
   var core=p.GetPart<Mutations>()?.GetMutationByName(Catalog.S(Catalog.Mutation(mid),"Class"));
   // Historical edges gate the effective core rank; v0.4.0 edges (CoreBasis="base") the trained base rank.
   bool baseBasis=Catalog.S(edge,"CoreBasis")=="base";int coreRank=core==null?0:baseBasis?core.BaseLevel:core.Level;
   result.Require(core!=null&&coreRank>=Catalog.N(edge,"Core"),"Core mutation "+(baseBasis?"base ":"")+"rank "+Catalog.S(edge,"Core")," (current "+(core==null?"missing":core.BaseLevel+" base / "+core.Level+" effective")+")");
   result.Require(RestTurns>=10&&!p.AreHostilesNearby(),"Rest safely for ten turns");
   result.Require(p.GetPart<Body>()!=null&&p.GetPart<Body>().GetDismemberedPartCount()==0,"Intact body required");
   int organRank=Catalog.S(edge,"Organ")==""?0:Catalog.N(edge,"Organ");
   if(organRank>0){var organ=p.GetPart<Mutations>()?.GetMutationByName(Catalog.S(Catalog.Mutation(Catalog.S(edge,"OrganId")),"Class"));
    result.Require(organ!=null&&organ.BaseLevel>=organRank,Catalog.S(Catalog.Mutation(Catalog.S(edge,"OrganId")),"Name")+" trained rank "+organRank," (base "+(organ==null?"missing":organ.BaseLevel+", effective "+organ.Level)+")");}
   var cultivation=p.GetPart<Mutations>()?.MutationList.OfType<IQebTechniqueOrgan>().ToList();
   result.Require(cultivation==null||cultivation.All(o=>o.Quiescent),"Let your Dao Domain or gathering technique end first",label:"No active Dao Domain or gathering technique");
   return result;
  }
  public void OpenEvolutionMenu() {Menu();}
  // Native status-page adapter. All progression stays in this coordinator.
  public bool StatusPageAvailable() {
   var p=ParentObject;
   if(!ActorAvailable(p)||!p.IsPlayer()||!p.IsOriginalPlayerBody()||p.GetGenotype()!="qeb.genotype.monster"||StateSchema!=1||OrganSchema!=1||Journal!=""||RecoveryError!="")return false;
   try {var f=Catalog.Form(FormId);return Catalog.S(f,"Starter")==Starter&&Catalog.N(f,"Rank")==Revision&&p.GetIntProperty("QebRank")==Revision;}catch{return false;}
  }
  const string Consequences="Permanent: level returns to 1, XP resets to 0 and ALL mutation ranks return to 1. Unspent OMP is forfeited. Earned HP/SP/AP rewards, skills, inventory, equipment, identity and world state are preserved by the existing transaction. Wounds are preserved proportionally; evolution is not a full heal. Retained abilities keep GUIDs/cooldowns; newly granted abilities begin on cooldown. Existing defensive effects keep their established strength and expiry. There is no ordinary menu reversal. Permanent attribute progression (v0.5.4): every evolution raises all six core attributes for good (Strength, Agility, Toughness, Intelligence, Willpower, Ego; the path's main attribute the most); these base gains are not undone by the level and mutation resets and grant no attribute or mutation points. Retained mastery (v0.5.0): each owned organ banks its trained strength at this commit, so its effective mastery never falls although the displayed rank returns to 1 (capped by stage). Innate-weapon tier and refinement are kept.";
  string CurrentText() {
   var p=ParentObject;var f=Catalog.Form(FormId);var ms=p.GetPart<Mutations>();
   return Catalog.S(f,"Name")+" | "+Catalog.S(Catalog.Form(Starter),"Name")+" lineage\n"+QebDescriptions.Branch(f)+" | transformation "+Revision+"/5 | level "+p.Stat("Level")+" | OMP "+OrganPoints+"\n\n"+QebDescriptions.Text("form",FormId)+(QudEvolutionBenchmark.QebCv.MonsterLine(p)==null?"":"\n"+QudEvolutionBenchmark.QebCv.MonsterLine(p))+"\n\nBase attributes: "+string.Join(", ",f.Elements("stat").Select(s=>Catalog.S(s,"Name")+" "+p.GetStat(Catalog.S(s,"Name")).BaseValue))+"\nHP "+p.Stat("Hitpoints")+" (base "+p.GetStat("Hitpoints").BaseValue+")\n"+string.Join("; ",f.Elements("mutation").Select(x=>{var m=ms.GetMutationByName(Catalog.S(Catalog.Mutation(Catalog.S(x,"Id")),"Class"));return Catalog.S(Catalog.Mutation(Catalog.S(x,"Id")),"Name")+": "+(m==null?"missing":m.BaseLevel+" base / "+m.Level+" effective | "+QebMastery.Explain(m));}))+"\n\nAnatomy: "+QebDescriptions.Body(Catalog.S(f,"Body"))+"\n"+QebDescriptions.Text("lineage",Starter,"Capabilities")+"\n\n"+QebInnateWeapon.Summary(p);
  }
  // v0.5.4: required level, remaining requirements and permanent attribute gains, shared by the popup preview (markup) and
  // the native Evolution page (plain). All gains come from Progression.Plan, the plan Evolve applies.
  internal string RequiredLevelLine(XElement edge) {int need=Catalog.N(edge,"Level"),now=ParentObject.Stat("Level");return "Required character level: "+need+" (current "+now+(now>=need?", met)":", "+(need-now)+" more to go)");}
  static string RemainingLine(Eligibility e) {return e.Reasons.Count==0?"Remaining requirements: none":"Remaining requirements ("+e.Reasons.Count+"): "+string.Join("; ",e.Reasons);}
  internal string GainsText(XElement edge,bool markup) {
   var p=ParentObject;var plan=Progression.Plan(edge);var sb=new System.Text.StringBuilder();
   sb.Append("Permanent attribute gains (base values, kept through level and mutation resets):\n");
   sb.Append("Main attribute: ").Append(markup?"{{W|"+plan.Main+"}}":plan.Main).Append(" (rises the most, +").Append(plan.GainOf(plan.Main)).Append("; every other core attribute rises too)");
   for(int i=0;i<Progression.Attributes.Length;i++){
    string n=Progression.Attributes[i];int now=p.GetStat(n).BaseValue,g=plan.Gain[i];bool main=n==plan.Main;
    string row=(main?"> ":"  ")+n+" "+now+" -> "+(now+g)+" (+"+g+")"+(main?" MAIN":"");
    sb.Append('\n').Append(main&&markup?"{{W|"+row+"}}":row);
   }
   return sb.ToString();
  }
  string PreviewText(XElement edge) {
   var p=ParentObject;var old=Catalog.Form(FormId);var f=Catalog.Form(Catalog.S(edge,"To"));string why=Gate(edge);string skill=Catalog.S(edge,"Skill");
   var owned=old.Elements("mutation").Select(x=>Catalog.S(x,"Id")).ToList();
   var eligibility=EvaluateEligibility(edge);
   return Catalog.ChoiceLabel(edge)+" | "+QebDescriptions.Branch(f)+" | transformation "+Catalog.S(f,"Rank")+"/5"+AscensionWarning(edge)+"\n"+QebDescriptions.Text("form",Catalog.S(f,"Id"))+"\n"+QebDescriptions.Text("branch",Catalog.S(f,"Path"))+"\n\n"+(why==""?"ELIGIBLE":"LOCKED")+"\n"+RequiredLevelLine(edge)+"\n"+RemainingLine(eligibility)+"\n"+string.Join("\n",eligibility.Checks.Where(s=>s.Contains("(current")||s.Contains("(base")||s.Contains("Learn ")||s.Contains("Rest safely")||s.Contains("Intact")))+"\n\n"+GainsText(edge,true)+"\nHP base "+p.GetStat("Hitpoints").BaseValue+" -> "+(p.GetStat("Hitpoints").BaseValue+HealthDelta(old,f))+" (catalog "+Catalog.S(f,"HP")+")\nAnatomy: "+QebDescriptions.Body(Catalog.S(old,"Body"))+" -> "+QebDescriptions.Body(Catalog.S(f,"Body"))+"\n\n"+string.Join("\n",f.Elements("mutation").Select(x=>{string id=Catalog.S(x,"Id");var m=Catalog.Mutation(id);string aid=Catalog.S(m,"Ability");return (owned.Contains(id)?"Retain ":"Gain ")+Catalog.S(m,"Name")+(Catalog.S(m,"Kind")=="cultivation"?" (cultivation organ, four techniques; transformation 5 adds the Dao Domain - Passive toggle)":Catalog.S(m,"Kind")=="law"?" (law organ: signature, support, Domain, ultimate and passive toggle by stage)":aid==""||aid=="none"?" (passive)":" / "+QebAbilityData.Ability(aid).GetAttribute("Name")+" (cooldown "+QebAbilityData.Ability(aid).GetAttribute("Cooldown")+")")+(owned.Contains(id)?"":"\n"+QebMutation.DescribeAny(QebAbilityData.Mutation(id),Catalog.N(f,"Rank")));}));
  }
  void Menu() {
   if(busy||menuOpen||Journal!=""||RecoveryError!=""||!ActorAvailable(ParentObject)||!ParentObject.IsPlayer()||!ParentObject.IsOriginalPlayerBody())return;
   menuOpen=true;
   try {Ready();if(RecoveryError!="")return;var edges=Catalog.EdgesFrom(FormId).ToList();
    var labels=edges.Select(e=>Catalog.ChoiceLabel(e)+": "+Catalog.S(Catalog.Form(Catalog.S(e,"To")),"Name")+" / "+QebDescriptions.Branch(Catalog.Form(Catalog.S(e,"To"))))
     .Zip(edges,(label,e)=>label+" - "+(Gate(e)==""?"ELIGIBLE":"LOCKED (inspect)")).ToList();
    labels.Add("Current form and capabilities");labels.Add("Train owned organs");labels.Add("Evolution consequences");
    string heritage=HeritageOrgan();if(heritage!=null)labels.Add("Attune heritage organ: "+Catalog.S(Catalog.Mutation(heritage),"Name")+" | "+HeritageReason());
    // v0.5.0 Objective A: innate-weapon tempering (shown only once the actor part exists).
    var innate=QebInnateWeapon.For(ParentObject);int innateIndex=-1;
    if(innate!=null){string innateWhy;innateIndex=labels.Count;labels.Add("Refine innate weapon: "+QebInnateWeapon.Realms[Math.Max(0,Math.Min(QebInnateWeapon.MaxTier,innate.Tier))]+" | "+(QebInnateWeapon.CanTemper(ParentObject,out innateWhy)?"Ready":innateWhy));}
    int selected=Popup.ShowOptionList(Title:"Monster Evolution | "+Catalog.S(Catalog.Form(FormId),"Name")+" | OMP "+OrganPoints,Options:labels,AllowEscape:true,Intro:"Inspect every branch, including locked forms. Branch choice is permanent. Inspection is free; escape closes without training or evolving.");
    if(selected<0)return;
    if(selected==edges.Count) {Popup.Show(CurrentText());return;}
    if(selected==edges.Count+1) {Train();return;}
    if(selected==edges.Count+2) {Popup.Show(Consequences);return;}
    if(selected==innateIndex) {InnateMenu();return;}
    if(selected==edges.Count+3&&heritage!=null) {AttuneMenu();return;}
    if(selected>=edges.Count)return;
    InspectEdge(edges[selected]);
   } catch(Exception ex) {Popup.Show("QEB: "+ex.Message);} finally {menuOpen=false;} }
  void InnateMenu() {
   var p=ParentObject;var w=QebInnateWeapon.For(p);if(w==null)return;
   string why;bool ready=QebInnateWeapon.CanTemper(p,out why);
   if(Popup.ShowOptionList(Title:"Refine innate weapon | tier "+w.Tier+"/"+QebInnateWeapon.MaxTier,Options:ready?new[]{"Back","Temper ("+QebInnateWeapon.TemperCost(w.Tier)+" refinement, one action)"}:new[]{"Back"},AllowEscape:true,Intro:QebInnateWeapon.Summary(p)+"\n\n"+why)!=1||!ready)return;
   if(!QebInnateWeapon.Temper(p)){QebInnateWeapon.CanTemper(p,out why);Popup.Show("Tempering canceled: "+why);}
  }
  void InspectEdge(XElement edge) {
    string why=Gate(edge);
    var target=Catalog.Form(Catalog.S(edge,"To"));
    int preview=Popup.ShowOptionList(Title:"Preview: "+Catalog.S(target,"Name"),Options:why==""?new[]{"Back","Review permanent evolution"}:new[]{"Back (requirements unmet)"},AllowEscape:true,Intro:PreviewText(edge));
    if(preview!=1||why!="")return;
    why=Gate(edge);if(why!=""){Popup.Show(why);return;}
    if(Popup.ShowOptionList(Title:"Confirm permanent evolution",Options:new[]{"Cancel","Become "+Catalog.S(target,"Name")},AllowEscape:true,Intro:Consequences+"\n\nForfeit "+OrganPoints+" OMP. Commit to "+QebDescriptions.Branch(target)+" permanently."+AscensionWarning(edge))!=1)return;
    why=Gate(edge); if(why!="") {Popup.Show(why);return;}
    Evolve(target);
  }
  // ---------------- v0.4.0 ascension warnings and heritage attunement ----------------
  public static string AscensionWarning(XElement edge) {
   var to=Catalog.Form(Catalog.S(edge,"To"));string a=Catalog.Alignment(to);
   if(a=="Primary"||Catalog.N(to,"Rank")!=2)return "";
   var from=Catalog.Form(Catalog.S(edge,"From"));
   return "\n\nIRREVERSIBLE "+a.ToUpper()+" ASCENSION: the later "+QebDescriptions.Branch(from)+" primary forms become permanently unavailable. Your Stage-1 organ and its technique, GUID and cooldown are kept but frozen at Stage 1; it never unlocks that route's later techniques. Body, gear, identity, skills and quests are preserved. Heritage attunement is unavailable on an ascension path.";
  }
  // Opt-in heritage overlay: historical non-Apex primary paths only, rank >= 3, never
  // on an ascension path, never on Apex. One action; no evolution, XP reset or OMP grant.
  public string HeritageOrgan() {
   try {
    var f=Catalog.Form(FormId);if(Catalog.Alignment(f)!="Primary")return null;
    string path=Catalog.S(f,"Path");if(path=="none"||path.EndsWith(".apex",StringComparison.Ordinal))return null;
    var law=LawData.Profile(path);return law!=null&&law.Kind=="heritage"?law.Organ:null;
   } catch {return null;}
  }
  public string HeritageReason() {
   string organ=HeritageOrgan();if(organ==null)return "Not available on this path";
   var ms=ParentObject.GetPart<Mutations>();if(ms!=null&&ms.GetMutationByName(Catalog.S(Catalog.Mutation(organ),"Class"))!=null)return "Attuned";
   if(Revision<3)return "Requires transformation 3";
   if(busy||Journal!=""||RecoveryError!=""||!TrainingContext())return "Evolution state not ready";
   var techniques=ms==null?null:ms.MutationList.OfType<IQebTechniqueOrgan>().ToList();
   if(techniques!=null&&!techniques.All(o=>o.Quiescent))return "Let your Domain or gathering technique end first";
   return "Ready";
  }
  void AttuneMenu() {
   string organ=HeritageOrgan();if(organ==null)return;string reason=HeritageReason();var d=Catalog.Mutation(organ);
   string intro=QebLawOrgan.Describe(LawData.ForOrgan(organ),Revision)+"\n\nAttunement is permanent for this character, costs one action and grants no OMP. It does not evolve you, reset level/XP or change mutation ranks. It adds this organ at rank 1, trainable with OMP like any owned organ. "+reason;
   if(Popup.ShowOptionList(Title:"Attune heritage organ | "+Catalog.S(d,"Name"),Options:reason=="Ready"?new[]{"Cancel","Attune (one action)"}:new[]{"Back"},AllowEscape:true,Intro:intro)!=1||reason!="Ready")return;
   string failure=Attune();if(failure!="")Popup.Show(failure);
  }
  public string Attune() {
   string reason=HeritageReason();if(reason!="Ready")return reason;
   var p=ParentObject;var ms=p.GetPart<Mutations>();string organ=HeritageOrgan();string cls=Catalog.S(Catalog.Mutation(organ),"Class");
   int level=p.Stat("Level"),xp=p.Stat("XP"),omp=OrganPoints;var before=ms.MutationList.ToDictionary(m=>m,m=>m.BaseLevel);
   busy=true;
   try {
    ms.QebAddMutationByClass(cls,1);var added=ms.GetMutationByName(cls);
    if(added==null)throw new InvalidOperationException("Heritage organ was not granted.");
    if(p.Stat("Level")!=level||p.Stat("XP")!=xp||OrganPoints!=omp||before.Any(kv=>!ms.MutationList.Contains(kv.Key)||kv.Key.BaseLevel!=kv.Value))
     {ms.RemoveMutation(added,false);throw new InvalidOperationException("Heritage attunement postcondition failed.");}
   } catch(Exception ex) {return "Attunement canceled: "+ex.Message;}
   finally {busy=false;ZeroMP();}
   p.UseEnergy(1000);
   return "";
  }
  // Organs the owner may train: the current form's catalog organs plus an attuned heritage organ.
  internal List<string> OwnedOrganIds() {
   var ids=Catalog.Form(FormId).Elements("mutation").Select(x=>Catalog.S(x,"Id")).Distinct().ToList();
   string heritage=HeritageOrgan();
   if(heritage!=null&&ParentObject.GetPart<Mutations>()?.GetMutationByName(Catalog.S(Catalog.Mutation(heritage),"Class"))!=null)ids.Add(heritage);
   return ids;
  }
  static int AttributeDelta(XElement old,XElement stat) {
   return Catalog.N(stat,"Value")-Catalog.N(old.Elements("stat").Single(s=>Catalog.S(s,"Name")==Catalog.S(stat,"Name")),"Value");
  }
  static int HealthDelta(XElement old,XElement target) {return Catalog.N(target,"HP")-Catalog.N(old,"HP");}
  void Train() {
   int level=ParentObject.Stat("Level");
   if(!TrainingContext()) {Popup.Show("Training requires your living original form in a healthy evolution state.");return;}
   var ms=ParentObject.GetPart<Mutations>(); if(ms==null) {Popup.Show("Mutation manager missing.");return;}
   var ids=OwnedOrganIds();
   var labels=ids.Select(id=>{var m=ms.GetMutationByName(Catalog.S(Catalog.Mutation(id),"Class"));return Catalog.S(Catalog.Mutation(id),"Name")+(m==null?" (not owned)":" rank "+m.BaseLevel+" -> "+(m.BaseLevel+1))+" | "+TrainingReason(m);}).ToList();
   int choice=Popup.ShowOptionList(Title:"Train owned organs | "+OrganPoints+" OMP",Options:labels,AllowEscape:true,Intro:"Inspect an organ to compare current and next rank. Cost: 1 OMP and one action. Character-level cap: "+level+". Native mutation caps also apply. No unowned mutations can be purchased.");
   if(choice<0||choice>=ids.Count)return;
   var organ=ms.GetMutationByName(Catalog.S(Catalog.Mutation(ids[choice]),"Class"));
   string reason=TrainingReason(organ);if(organ==null){Popup.Show(reason);return;}
   int action=Popup.ShowOptionList(Title:organ.GetDisplayName()+" | rank "+organ.BaseLevel+" -> "+(organ.BaseLevel+1),Options:reason=="Ready"?new[]{"Cancel","Train (1 OMP, one action)"}:new[]{"Back"},AllowEscape:true,Intro:organ.GetDescription()+"\n\nCURRENT\n"+organ.GetLevelText(organ.BaseLevel)+"\n\nNEXT\n"+organ.GetLevelText(organ.BaseLevel+1)+"\n\n"+reason+" | character-level cap "+ParentObject.Stat("Level"));
   if(action!=1||!TrainingContext())return;
   string failure=TryTrainOrgan(ms,organ);
   if(failure!="")Popup.Show(failure);
  }
  string TryTrainOrgan(Mutations mutations,BaseMutation organ) {
   string reason=TrainingReason(organ);
   if(reason!="Ready")return reason;
   if(!mutations.MutationList.Contains(organ))return "This organ is no longer owned.";
   int old=organ.BaseLevel,points=OrganPoints;
   try {mutations.LevelMutation(organ,old+1);if(organ.BaseLevel!=old+1)throw new InvalidOperationException("Rank change failed.");ParentObject.UseEnergy(1000);OrganPoints--;}
   catch {OrganPoints=points;mutations.LevelMutation(organ,old);throw;}
   return "";
  }
  bool TrainingContext(){return !busy&&Journal==""&&RecoveryError==""&&ValidateStoredState()&&ParentObject.IsPlayer()&&ActorAvailable(ParentObject)&&ParentObject.IsOriginalPlayerBody()&&ParentObject.GetPart<Body>()!=null&&ParentObject.GetPart<Body>().Anatomy==Catalog.S(Catalog.Form(FormId),"Body");}
  string TrainingReason(BaseMutation organ){if(organ==null)return "Not owned";if(OrganPoints<1)return "Need 1 OMP";if(organ.BaseLevel>=ParentObject.Stat("Level"))return "At character-level cap";if(!organ.CanIncreaseLevel())return "Native mutation cap";return "Ready";}
  void Evolve(XElement target) {
   if(busy||Journal!="")throw new InvalidOperationException("Evolution transaction already active.");
   if(!ValidateStoredState()||RecoveryError!="")throw new InvalidOperationException("Evolution state requires recovery: "+RecoveryError);
   var p=ParentObject;var ms=p.GetPart<Mutations>();var body=p.GetPart<Body>();var old=Catalog.Form(FormId);
   if(ms==null||body==null||body.Anatomy!=Catalog.S(old,"Body")||!ActorAvailable(p))throw new InvalidOperationException("Evolution requires the living current form and its mutation manager.");
   if(Catalog.S(target,"Parent")!=FormId || Catalog.S(target,"Starter")!=Starter || Catalog.N(target,"Rank")!=Revision+1 || Catalog.N(old,"Rank")!=Revision || p.GetIntProperty("QebRank")!=Revision)
    throw new InvalidOperationException("Stale, repeated or nonadjacent evolution transaction.");
   // v0.5.4: the one shared attribute plan of this edge, resolved before anything is written.
   var edgeIn=Catalog.Edge(Catalog.S(target,"Id"));
   if(edgeIn==null||Catalog.S(edgeIn,"From")!=FormId)throw new InvalidOperationException("Stale, repeated or nonadjacent evolution transaction.");
   var attributePlan=Progression.Plan(edgeIn);
   bool rebuild=body.Anatomy!=Catalog.S(target,"Body");
   var bodySnapshot=QebBodyAdapter.Preflight(p,Catalog.S(target,"Body"));
   foreach(var id in old.Elements("mutation").Select(x=>Catalog.S(x,"Id"))) if(ms.GetMutationByName(Catalog.S(Catalog.Mutation(id),"Class"))==null)throw new InvalidOperationException("Missing owned mutation "+id);
   if(ms.MutationList.Any(m=>m.CapOverride>1))throw new InvalidOperationException("External mutation cap override prevents safe rank-one reset.");
   int peakIntelligence=p.GetIntProperty("PeakIntelligence"),peakToughness=p.GetIntProperty("PeakToughness");
   var stats=p.Statistics.ToDictionary(x=>x.Key,x=>new[]{x.Value.BaseValue,x.Value.Bonus,x.Value.Penalty});
   var mutations=ms.MutationList.ToDictionary(x=>x,x=>new[]{x.BaseLevel,x.GetRapidLevelAmount(),x.CapOverride});
   var abilities=p.GetPart<ActivatedAbilities>();
   var retainedAbilities=abilities==null?new Dictionary<Guid,int>():abilities.AbilityByGuid.ToDictionary(x=>x.Key,x=>x.Value.Cooldown);
   var added=new List<BaseMutation>(); string priorForm=FormId;int priorRank=p.GetIntProperty("QebRank");int priorOMP=OrganPoints,priorAwarded=OrganAwardedThrough;
   string tile=p.GetPart<Render>().Tile,display=p.GetPart<Render>().DisplayName,species=p.GetStringProperty("Species"),colors=p.GetPart<Render>().ColorString,detail=p.GetPart<Render>().DetailColor;
   foreach(var organ in ms.MutationList.OfType<IQebTechniqueOrgan>())if(!organ.Quiescent)throw new InvalidOperationException("A Dao Domain or gathering technique is still active.");
   // v0.5.0 retained mastery: plan from the PRE-evolution stage and trained BaseLevel (writes nothing).
   var masteryPlan=QebMastery.Capture(p);
   var journal=new XmlDocument(); var before=journal.CreateElement("before");journal.AppendChild(before);before.SetAttribute("Form",FormId);before.SetAttribute("Revision",Revision.ToString());before.SetAttribute("OMP",OrganPoints.ToString());before.SetAttribute("OMPAwardedThrough",OrganAwardedThrough.ToString());
   foreach(var entry in stats) {var st=journal.CreateElement("stat");st.SetAttribute("Name",entry.Key);st.SetAttribute("Base",entry.Value[0].ToString());st.SetAttribute("Bonus",entry.Value[1].ToString());st.SetAttribute("Penalty",entry.Value[2].ToString());before.AppendChild(st);}
   Journal=journal.OuterXml;busy=true;
   try {
    QebBodyAdapter.Apply(p,Catalog.S(target,"Body"),bodySnapshot);
    p.SetIntProperty("QebRank",Catalog.N(target,"Rank"));pendingForm=Catalog.S(target,"Id");
    // v0.5.4: the six core attributes rise by the shared plan (permanent BaseValue, applied exactly once here; the
    // stat snapshot above restores them on rollback). Any other catalogue stat keeps its historical delta.
    foreach(var s in target.Elements("stat")) {string n=Catalog.S(s,"Name");if(!Progression.IsAttribute(n))p.GetStat(n).BaseValue+=AttributeDelta(old,s);}
    for(int i=0;i<Progression.Attributes.Length;i++)p.GetStat(Progression.Attributes[i]).BaseValue+=attributePlan.Gain[i];
    var hp=p.GetStat("Hitpoints");int beforeMax=stats["Hitpoints"][0]+stats["Hitpoints"][1];int beforeCurrent=beforeMax-stats["Hitpoints"][2];
    hp.BaseValue=stats["Hitpoints"][0]+HealthDelta(old,target);
    p.GetStat("XP").BaseValue=0;p.GetStat("Level").BaseValue=1;
    foreach(var id in target.Elements("mutation").Select(x=>Catalog.S(x,"Id"))) {string cls=Catalog.S(Catalog.Mutation(id),"Class");if(ms.GetMutationByName(cls)==null) {ms.QebAddMutationByClass(cls,1);added.Add(ms.GetMutationByName(cls));}}
    foreach(var m in ms.MutationList) {m.SetRapidLevelAmount(0,false);ms.LevelMutation(m,1);m.SyncLevel();if(m.BaseLevel!=1||m.Level!=1)throw new InvalidOperationException("Effective mutation reset rejected: "+m.Name);}
    hp.Penalty=Math.Max(0,hp.BaseValue+hp.Bonus-Math.Max(1,Math.Min(beforeCurrent,(int)((long)beforeCurrent*(hp.BaseValue+hp.Bonus)/Math.Max(1,beforeMax)))));
    p.GetPart<Render>().Tile=Catalog.S(target,"Tile");if(!p.HasProperName)p.GetPart<Render>().DisplayName=Catalog.S(target,"Name");p.SetStringProperty("Species",Catalog.S(target,"Name"));
    // Only Apex forms author colours different from their parent; older branches are untouched.
    if(Catalog.S(target,"Color")!=Catalog.S(old,"Color")||Catalog.S(target,"Detail")!=Catalog.S(old,"Detail")){p.GetPart<Render>().ColorString=Catalog.S(target,"Color");p.GetPart<Render>().DetailColor=Catalog.S(target,"Detail");}
    // Retained cultivation organs unlock this rank's techniques (idempotent, GUID-preserving).
    foreach(var organ in ms.MutationList.OfType<IQebTechniqueOrgan>().ToList())organ.Sync(p,true);
    foreach(var points in new[]{"SP","AP"}) {var preserved=p.GetStat(points);preserved.BaseValue=stats[points][0];preserved.Bonus=stats[points][1];preserved.Penalty=stats[points][2];}
    if(p.Stat("Level")!=1||p.Stat("XP")!=0)throw new InvalidOperationException("Level/XP reset failed.");
    QebBodyAdapter.Validate(p,bodySnapshot);
    // v0.5.0 innate weapon: in-place re-decoration AFTER identity validation, then prove identity again.
    QebInnateWeapon.Refresh(p);
    QebBodyAdapter.Validate(p,bodySnapshot);
    if(p.GetIntProperty("QebRank")!=Catalog.N(target,"Rank"))throw new InvalidOperationException("Evolution rank postcondition failed.");
    foreach(var points in new[]{"SP","AP"}) {var preserved=p.GetStat(points);if(preserved.BaseValue!=stats[points][0]||preserved.Bonus!=stats[points][1]||preserved.Penalty!=stats[points][2])throw new InvalidOperationException("Point preservation failed: "+points);}
    foreach(var kept in mutations.Keys)if(!ms.MutationList.Contains(kept))throw new InvalidOperationException("Evolution removed a retained mutation.");
    foreach(var id in target.Elements("mutation").Select(x=>Catalog.S(x,"Id")))if(ms.GetMutationByName(Catalog.S(Catalog.Mutation(id),"Class"))==null)throw new InvalidOperationException("Evolution target grant missing: "+id);
    foreach(var kept in retainedAbilities)if(abilities==null||!abilities.AbilityByGuid.ContainsKey(kept.Key)||abilities.AbilityByGuid[kept.Key].Cooldown!=kept.Value)throw new InvalidOperationException("Evolution changed a retained ability or cooldown.");
    // v0.5.4 postcondition: every core attribute's BASE rose by exactly its planned gain and the main gain is strictly the
    // largest; otherwise the transaction throws and the rollback below restores the snapshot (nothing is awarded).
    string planWhy=Progression.Violation(attributePlan);if(planWhy!=null)throw new InvalidOperationException("Attribute progression postcondition failed: "+planWhy);
    for(int i=0;i<Progression.Attributes.Length;i++){string n=Progression.Attributes[i];int want=stats[n][0]+attributePlan.Gain[i];
     if(p.GetStat(n).BaseValue!=want)throw new InvalidOperationException("Attribute progression postcondition failed: "+n+" base "+p.GetStat(n).BaseValue+" != "+want+".");}
    // Commit point: bank retained mastery (max, idempotent) together with the form/revision change.
    QebMastery.RecordAtCommit(p,masteryPlan);
    FormId=Catalog.S(target,"Id");Revision++;TrainedLevel=0;RestTurns=0;OrganPoints=0;OrganAwardedThrough=1;Journal="";
   } catch(Exception ex) {
    pendingForm=null;
    try {QebMastery.Rollback(p,masteryPlan);QebBodyAdapter.Restore(p,bodySnapshot);foreach(var m in ms.MutationList.Where(m=>!mutations.ContainsKey(m)).ToList())ms.RemoveMutation(m,false);
     foreach(var kv in stats) {var s=p.GetStat(kv.Key);s.BaseValue=kv.Value[0];s.Bonus=kv.Value[1];s.Penalty=kv.Value[2];}
     p.SetIntProperty("QebRank",priorRank);p.SetIntProperty("PeakIntelligence",peakIntelligence,true);p.SetIntProperty("PeakToughness",peakToughness,true);
     foreach(var kv in mutations) {kv.Key.CapOverride=kv.Value[2];kv.Key.SetRapidLevelAmount(kv.Value[1],false);ms.LevelMutation(kv.Key,kv.Value[0]);kv.Key.SyncLevel();}
     // Remove exactly the technique handles this failed transition unlocked.
     foreach(var organ in ms.MutationList.OfType<IQebTechniqueOrgan>().ToList())organ.Sync(p,false);
     p.SetIntProperty("PeakIntelligence",peakIntelligence,true);p.SetIntProperty("PeakToughness",peakToughness,true);
     foreach(var kept in retainedAbilities) {
      if(abilities==null||!abilities.AbilityByGuid.ContainsKey(kept.Key))throw new InvalidOperationException("A retained ability could not be restored.");
      abilities.AbilityByGuid[kept.Key].Cooldown=kept.Value;
     }
     // Restoring Toughness/Level and mutation lifecycles can recalculate HP after
     // its earlier dictionary entry. Restore HP last, then verify the snapshot.
     var restoredHP=p.GetStat("Hitpoints");var priorHP=stats["Hitpoints"];
     restoredHP.BaseValue=priorHP[0];restoredHP.Bonus=priorHP[1];restoredHP.Penalty=priorHP[2];
     foreach(var kv in stats) {var s=p.GetStat(kv.Key);if(s.BaseValue!=kv.Value[0]||s.Bonus!=kv.Value[1]||s.Penalty!=kv.Value[2])throw new InvalidOperationException("Rollback statistic mismatch: "+kv.Key);}
     QebBodyAdapter.ValidateRestored(p,bodySnapshot);
     p.GetPart<Render>().Tile=tile;p.GetPart<Render>().DisplayName=display;p.GetPart<Render>().ColorString=colors;p.GetPart<Render>().DetailColor=detail;p.SetStringProperty("Species",species,true);FormId=priorForm;OrganPoints=priorOMP;OrganAwardedThrough=priorAwarded;Journal="";
     // Innate tier was never changed by the transaction; re-project it onto the restored form.
     QebInnateWeapon.Refresh(p);
    } catch(Exception recovery) {RecoveryError="Rollback failed: "+recovery.Message+". Reload a pre-evolution disposable save.";}
    throw new InvalidOperationException("Evolution canceled: "+ex.Message,ex);
   } finally {pendingForm=null;busy=false;QebMastery.Release(masteryPlan);ZeroMP();}
   // Committed form: re-project once more so form-derived riders (InnateElement) follow FormId.
   QebInnateWeapon.Refresh(p);
   // v0.5.0 (K1 follow-up): a committed form whose catalog row declares Thermal gains the thermal part. Reached only
   // after the commit (the catch above rethrows), outside validation and rollback; idempotent, never removes a
   // part, and a failure is logged without touching the committed transaction.
   EnsureThermal(p);
   p.UseEnergy(1000);
   // v0.5.0 (M5-evo-anim, F-03/F-04): presentation only, after the successful commit; never throws, writes no state.
   QudEvolutionBenchmark.QebEvoAnim.Committed(p,priorForm,FormId);
  }
 }
}












