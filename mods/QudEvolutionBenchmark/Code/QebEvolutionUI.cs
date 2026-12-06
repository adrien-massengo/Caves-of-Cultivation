using System;
using System.Linq;
using Qud.UI;
using XRL;
using XRL.UI.Framework;
using XRL.World;
using XRL.World.Parts;

namespace QudEvolutionBenchmark {
 [InventoryAndEquipmentStatusScreen.HasEquipmentScreenCommandsCallback]
 public static class QebEvolutionUI {
  const string Command="QebMonsterEvolution";
  [InventoryAndEquipmentStatusScreen.EquipmentScreenCommandsCallback]
  public static void InventoryCommands(NavigationContext context,InventoryAndEquipmentStatusScreen screen) {
   context.menuOptionDescriptions.RemoveAll(x=>x.Id==Command);
   context.commandHandlers.Remove(Command);
   var actor=screen.GO;
   if(actor==null||actor!=The.Player||actor.GetGenotype()!="qeb.genotype.monster"||actor.GetPart<QebEvolutionPart>()==null)return;
   context.menuOptionDescriptions.Add(new MenuOption{Id=Command,InputCommand=Command,Description="Monster Evolution",KeyDescription=""});
   context.commandHandlers[Command]=OpenCurrent;
  }
  static void OpenCurrent() {
   // Native UI owns the current screen. Capture only identity across the queue,
   // never a pooled actor, screen or part; re-resolve on the game thread.
   var actor=The.Player;if(actor==null)return;string id=actor.ID;
   var screens=UnityEngine.Resources.FindObjectsOfTypeAll<InventoryAndEquipmentStatusScreen>().Where(x=>x.gameObject.activeInHierarchy).ToArray();
   if(screens.Length!=1||screens[0].GO!=actor)return;
   var roots=UnityEngine.Resources.FindObjectsOfTypeAll<StatusScreensScreen>().Where(x=>x.gameObject.activeInHierarchy).ToArray();
   if(roots.Length!=1)return;
   roots[0].Exit();
   GameManager.Instance.gameQueue.queueTask(()=>{
    var current=The.Player;
    if(current!=null&&current.ID==id&&current.GetGenotype()=="qeb.genotype.monster")current.GetPart<QebEvolutionPart>()?.OpenEvolutionMenu();
   });
  }
 }
}
