using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using XRL;
namespace QudEvolutionBenchmark {
 public static class QebDescriptions {
  static Dictionary<string,XmlElement> entries;
  static void Load(){if(entries!=null)return;
   var files=DataManager.GetXMLFilesWithRoot("qebDescriptions");
   if(files.Count!=1)throw new InvalidOperationException("Exactly one QEB description catalog required.");
   var doc=new XmlDocument();doc.Load(files[0].Path);
   if(doc.DocumentElement.GetAttribute("SchemaVersion")!="1")throw new InvalidOperationException("Unknown description schema.");
   var map=new Dictionary<string,XmlElement>();
   foreach(XmlElement e in doc.DocumentElement.ChildNodes){if(string.IsNullOrWhiteSpace(e.GetAttribute("Text")))throw new InvalidOperationException("Empty description.");map.Add(e.Name+":"+e.GetAttribute("Id"),e);}
   var forms=Catalog.Root.Element("forms").Elements("form").ToList();
   foreach(var f in forms){string id=Catalog.S(f,"Id");if(!map.ContainsKey("form:"+id)||!map.ContainsKey("lineage:"+Catalog.S(f,"Starter")))throw new InvalidOperationException("Missing form/lineage prose.");string path=Catalog.S(f,"Path");if(path!="none"&&!map.ContainsKey("branch:"+path))throw new InvalidOperationException("Missing branch prose.");}
   int expected=forms.Count+forms.Select(f=>Catalog.S(f,"Starter")).Distinct().Count()+forms.Select(f=>Catalog.S(f,"Path")).Where(x=>x!="none").Distinct().Count();
   if(map.Count!=expected)throw new InvalidOperationException("Unexpected prose owner count.");
   // v0.5.0 (H-04): optional prose for historical forms whose baseline row is rank-template text. The baseline file
   // is not edited (pure-insertion ledger); FlavourText.xml (scripts/v050/flavour_text.py) only supplies a form's Text.
   var prose=new Dictionary<string,string>();
   var extra=DataManager.GetXMLFilesWithRoot("qebFlavour");
   if(extra.Count>1)throw new InvalidOperationException("At most one QEB flavour catalog allowed.");
   if(extra.Count==1){
    var fdoc=new XmlDocument();fdoc.Load(extra[0].Path);
    if(fdoc.DocumentElement.GetAttribute("SchemaVersion")!="1")throw new InvalidOperationException("Unknown flavour schema.");
    foreach(var e in fdoc.DocumentElement.ChildNodes.OfType<XmlElement>()){
     string id=e.GetAttribute("Id"),t=e.GetAttribute("Text");
     if(e.Name!="form"||!map.ContainsKey("form:"+id)||string.IsNullOrWhiteSpace(t)||prose.ContainsKey(id))throw new InvalidOperationException("Bad flavour row "+id);
     prose.Add(id,t);
    }
   }
   flavour=prose;entries=map;
  }
  static Dictionary<string,string> flavour;
  public static string Text(string kind,string id,string field="Text"){Load();string t;if(kind=="form"&&field=="Text"&&flavour.TryGetValue(id,out t))return t;return entries[kind+":"+id].GetAttribute(field);}
  public static string Branch(XElement form){string id=Catalog.S(form,"Path");return id=="none"?"Unchosen":Text("branch",id,"Name");}
  public static string Body(string id){switch(id){case "qeb.body.ooze":return "Ooze surface and pseudopod";case "qeb.body.serpent":return "Serpent: head, bite, tail";case "qeb.body.humanoid":return "Humanoid";case "qeb.body.fluid-core":return "Handless fluid core";case "qeb.body.air-core":return "Handless air core";case "qeb.body.flame-core":return "Handless flame core";case "qeb.body.stone-core":return "Handless stone core and mineral base";case "qeb.body.crystal-core":return "Handless crystal core and mineral base";case "qeb.body.orbital-core":return "Handless orbital core";case "qeb.body.angel":return "Winged humanoid: two hands, back, feet";case "qeb.body.devil":return "Horned humanoid: two hands, back, feet";case "qeb.body.taotie":return "Handless quadruped: maw, back, four feet";case "qeb.body.shade":return "Handless shade: head, face, back, spirit core";case "qeb.body.swarm-core":return "Handless swarm: biting swarm mass, knot jewel, back";case "qeb.body.hive-drone":return "Drone: biting carapace";case "qeb.body.void-core":return "Handless void core: rim and back";case "qeb.body.clepsydra-core":return "Handless water-clock core: gnomon dial and back";case "qeb.body.fold-core":return "Handless fold core: cutting crease and back";case "qeb.body.soul-core":return "Handless soul core: head, face, back, essence kernel";case "qeb.body.kirin":return "Handless quadruped: horned head, back, four feet";case "qeb.body.drake":return "Handless drake: biting head, pearl gullet, back, four feet, tail";default:return "Unrecognized anatomy";}}
 }
}
