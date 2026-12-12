using System;
using System.Linq;
using Qud.UI;
using XRL;
using XRL.UI.Framework;
using XRL.World;
using XRL.World.Parts;

namespace QudEvolutionBenchmark {
 // "Monster Evolution" command on the inventory/equipment status screen.
 // Game contract (v0.6.1.5 compatibility): build 2.0.211 registered screen commands through the
 // nested InventoryAndEquipmentStatusScreen.(Has)EquipmentScreenCommandsCallback attributes; build 2.0.213
 // (Diaspora branch) removed them and calls IInventoryUIPlugin.BeforeShow(screen, screenGlobalContext) on every
 // class marked [InventoryUIPlugin]. The game's mod compiler defines BUILD_<major>_<minor>_<build>
 // (XRL.ModManager.GetCompilerService), so each build compiles only the registration it has.
 // The command logic below is identical for both builds.
#if VERSION_1_0
 [InventoryAndEquipmentStatusScreen.HasEquipmentScreenCommandsCallback]
 public static class QebEvolutionUI {
  [InventoryAndEquipmentStatusScreen.EquipmentScreenCommandsCallback]
  public static void InventoryCommands(NavigationContext context,InventoryAndEquipmentStatusScreen screen)=>QebEvolutionUICommand.Add(context,screen);
 }
#else
 [InventoryUIPlugin]
 public class QebEvolutionUI : IInventoryUIPlugin {
  public override void BeforeShow(InventoryAndEquipmentStatusScreen Screen,NavigationContext Context)=>QebEvolutionUICommand.Add(Context,Screen);
 }
#endif

 public static class QebEvolutionUICommand {
  const string Command="QebMonsterEvolution";
  public static void Add(NavigationContext context,InventoryAndEquipmentStatusScreen screen) {
   if(context==null||screen==null)return;
   context.menuOptionDescriptions?.RemoveAll(x=>x.Id==Command);
   context.commandHandlers?.Remove(Command);
   var actor=screen.GO;
   if(actor==null||actor!=The.Player||actor.GetGenotype()!="qeb.genotype.monster"||actor.GetPart<QebEvolutionPart>()==null)return;
   if(context.menuOptionDescriptions==null||context.commandHandlers==null)return;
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
