using System;
using System.Collections.Generic;
using System.Linq;
using Qud.UI;
using XRL;
using XRL.UI.Framework;
using XRL.World.Parts;
using UnityEngine;
using UnityEngine.UI;
using Actor=XRL.World.GameObject;

namespace QudEvolutionBenchmark {
 [HasModSensitiveStaticCache]
 public static class QebEvolutionStatusRegistration {
  [ModSensitiveCacheInit] public static void Init() {
   // One bounded UI task per native mod initialization. No polling or retained root.
   GameManager.Instance?.uiQueue.queueTask(()=>{
    var root=StatusScreensScreen.instance;
    if(root==null){MetricsManager.LogWarning("QEB Evolution: status root unavailable; existing evolution interface retained.");return;}
    if(root.GetComponent<QebEvolutionStatusOwner>()==null)root.gameObject.AddComponent<QebEvolutionStatusOwner>();
   });
  }
 }
 public sealed class QebEvolutionStatusOwner : MonoBehaviour {
  StatusScreensScreen root;
  QebEvolutionStatusPage page;
  bool changing,failed;
  int entryVersion;
  void Awake(){Attach(GetComponent<StatusScreensScreen>());}
  public void Attach(StatusScreensScreen value) {
   if(root!=null||value==null)return;
   root=value;
   root.navigationContext.enterHandler+=Enter;
   root.navigationContext.exitHandler+=Leave;
  }
  void Enter() {
   ++entryVersion;
   if(changing||failed||root==null)return;
   changing=true;
   try {
    var actor=The.Player;
    bool valid=actor!=null&&StatusScreensScreen.GO==actor&&actor.GetPart<QebEvolutionPart>()?.StatusPageAvailable()==true;
    if(!valid){Remove();return;}
    if(page!=null&&root.Screens.Contains(page.transform))return;
    if(page!=null){root.Screens.Add(page.transform);return;}
    var obj=new UnityEngine.GameObject("QEB Evolution",typeof(RectTransform));
    obj.transform.SetParent(root.Screens[0].parent,false);
    obj.transform.SetSiblingIndex(root.Screens.Count);
    page=obj.AddComponent<QebEvolutionStatusPage>();
    page.Build();obj.SetActive(false);
    root.Screens.Add(obj.transform);
   }catch(Exception ex){failed=true;Remove();if(page!=null){UnityEngine.Object.Destroy(page.gameObject);page=null;}MetricsManager.LogWarning("QEB Evolution page initialization failed; fallback retained: "+ex.Message);}
   finally{changing=false;}
  }
  void Leave() {
   // Navigation propagates exit on page switches and popup suspension too.
   // Native Exit enumerates Screens; remove only after it has finished hiding.
   int version=entryVersion;
   GameManager.Instance?.uiQueue.queueTask(()=>{if(this!=null&&version==entryVersion&&root!=null&&!root.Visible&&!root.navigationContext.IsActive()&&(page==null||!page.ActionPending))Remove();});
  }
  void Remove() {
   if(page==null)return;
   var closing=root;var navigation=page.Context;
   bool selected=navigation!=null&&navigation.IsActive(false);
   int at=root==null?-1:root.Screens.IndexOf(page.transform);
   if(at>=0){root.Screens.RemoveAt(at);if(root.CurrentScreen>=root.Screens.Count)root.CurrentScreen=1;root.horizNav.contexts.Remove(page.Context);}
   // Native activeScreen is private and retains the last screen. Keep one valid,
   // hidden reusable page per root, just like native pages; clear actor identity.
   page.HideScreen();if(page.Context!=null)page.Context.parentContext=null;
   // A context can become invalid while its owned page is selected. Complete the
   // native task after the current navigation/initialization call unwinds, so a
   // detached page context cannot strand Back/Escape. Never close another page.
   if(selected&&closing!=null&&closing.Visible)GameManager.Instance?.uiQueue.queueTask(()=>{
    if(closing!=null&&closing.Visible&&ReferenceEquals(NavigationController.instance.activeContext,navigation))closing.Exit();
   });
  }
  void OnDestroy() {
   if(root!=null){root.navigationContext.enterHandler-=Enter;root.navigationContext.exitHandler-=Leave;Remove();}
   if(page!=null)UnityEngine.Object.Destroy(page.gameObject);
  }
 }
}
