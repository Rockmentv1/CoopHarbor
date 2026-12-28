using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace Rockmen {
 // Process-local, monotonic clock. No stored timestamp, telemetry or network access.
 internal sealed class HelpOfferClock {
  readonly Func<TimeSpan> now;
  string game;
  TimeSpan? activeSince;
  bool offered,attempt;
  internal HelpOfferClock(Func<TimeSpan> now){this.now=now;}
  internal static TimeSpan MonoNow(){return TimeSpan.FromSeconds((double)Stopwatch.GetTimestamp()/Stopwatch.Frequency);}
  internal void Begin(string key){game=key;activeSince=null;offered=false;attempt=!String.IsNullOrEmpty(key);}
  internal void Select(string key){if(game!=key)Begin(key);}
  internal bool Tick(bool active){if(!attempt||offered)return false;if(!active){activeSince=null;return false;}
   var t=now();if(!activeSince.HasValue||t<activeSince.Value){activeSince=t;return false;}
   if(t-activeSince.Value<TimeSpan.FromMinutes(20))return false;
   offered=true;return true;
  }
  internal void Manual(){offered=true;activeSince=null;}
  internal void End(){attempt=false;activeSince=null;offered=false;game=null;}
 }
 internal sealed class HelpStep {
  internal readonly Control Target;internal readonly string Title,Body;
  internal HelpStep(Control target,string title,string body){Target=target;Title=L.T(title);Body=L.T(body);}
 }
 internal sealed class HelpGuide : TableLayoutPanel {
  readonly Button open,next,prev,close,yes,no;readonly TableLayoutPanel guideNav,inviteNav;readonly Label title,body;
  readonly Func<List<HelpStep>> steps;readonly Action manual,focusTarget;readonly FaultBoundary guard;
  readonly List<HelpStep> empty=new List<HelpStep>();
  List<HelpStep> current;int index;Control target;string oldDescription;HelpSpotlight spotlight;readonly Func<bool> reducedMotion;
  internal string Mode{get;private set;}
  internal Control Target{get{return target;}}
  internal string StepTitle{get{return title.Text;}}
  internal string StepBody{get{return body.Text;}}
  internal HelpGuide(int width,Func<List<HelpStep>> steps,Action manual=null,Action focusTarget=null,FaultBoundary boundary=null,Func<bool> reducedMotion=null){
   this.steps=steps;this.manual=manual;this.focusTarget=focusTarget;this.reducedMotion=reducedMotion;guard=boundary??new FaultBoundary(new FaultJournal(Engine.AppDir,"help-faults.log").Write);current=empty;Mode="closed";
   Name="ContextHelp";AccessibleName="Пошаговая помощь";ColumnCount=1;RowCount=5;ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int n=0;n<5;n++)RowStyles.Add(new RowStyle(SizeType.AutoSize));AutoSize=true;AutoSizeMode=AutoSizeMode.GrowAndShrink;Dock=DockStyle.Fill;Margin=new Padding(0,5,0,0);Padding=new Padding(2);MaximumSize=new Size(width,0);
   open=Small("Помощь",(a,b)=>Guard(()=>Start()));open.Name="OpenHelp";open.AccessibleDescription="Открыть пошаговую помощь без изменения данных";open.Width=115;Controls.Add(open,0,0);
   title=Theme.Label("",11,true);title.Name="HelpTitle";title.MaximumSize=new Size(width-8,0);title.Margin=new Padding(0,4,0,4);Controls.Add(title,0,1);
   body=Theme.Label("",10);body.Name="HelpBody";body.MaximumSize=new Size(width-8,0);body.Margin=new Padding(0,0,0,5);Controls.Add(body,0,2);
   guideNav=new TableLayoutPanel{AutoSize=true,ColumnCount=3,RowCount=1,Margin=new Padding(0),Dock=DockStyle.Left};inviteNav=new TableLayoutPanel{AutoSize=true,ColumnCount=2,RowCount=1,Margin=new Padding(0),Dock=DockStyle.Left};
   prev=Small("Назад",(a,b)=>Guard(()=>Back()));next=Small("Далее",(a,b)=>Guard(()=>Next()));close=Small("Закрыть",(a,b)=>Guard(()=>CloseGuide()));yes=Small("Да, помочь",(a,b)=>Guard(()=>Start()));no=Small("Не сейчас",(a,b)=>Guard(()=>CloseGuide()));yes.Width=no.Width=105;prev.Name="HelpBack";next.Name="HelpNext";close.Name="HelpClose";yes.Name="HelpAccept";no.Name="HelpDismiss";
   guideNav.Controls.Add(prev,0,0);guideNav.Controls.Add(next,1,0);guideNav.Controls.Add(close,2,0);inviteNav.Controls.Add(yes,0,0);inviteNav.Controls.Add(no,1,0);Controls.Add(guideNav,0,3);Controls.Add(inviteNav,0,4);Render();
  }
  internal void SetContext(string game){
   AccessibleName=String.IsNullOrWhiteSpace(game)?"Пошаговая помощь":"Пошаговая помощь · "+game;
   open.AccessibleName=String.IsNullOrWhiteSpace(game)?"Помощь":"Помощь · "+game;
   open.AccessibleDescription="Открыть "+(String.IsNullOrWhiteSpace(game)?"пошаговую помощь":"пошаговое руководство для "+game)+" без изменения данных";
  }
  internal void Guard(Action action){if(!guard.Run("ui.help",action,true)){try{CloseGuide();}catch{}}}
  static Button Small(string text,EventHandler click){var b=Theme.Button(text,click);b.AutoSize=false;b.MinimumSize=new Size(64,30);b.Size=new Size(L.Current=="ru"?78:100,30);b.Font=Theme.Font(10);b.Padding=new Padding(5,1,5,1);b.Margin=new Padding(0,0,3,4);return b;}
  internal void Invite(){if(Mode!="closed")return;Mode="invite";title.Text=L.T("Вам помочь в создании сервера?");body.Text=L.T("Если не получается, покажем нужные поля. Вы сами решаете, что нажать.");Render();}
  internal void Start(){if(manual!=null)manual();ClearTarget();current=steps()??empty;index=0;if(current.Count==0){CloseGuide();return;}Mode="guide";ShowStep();}
  internal void Next(){if(Mode!="guide")return;if(index+1>=current.Count){CloseGuide();return;}index++;ShowStep();}
  internal void Back(){if(Mode=="guide"&&index>0){index--;ShowStep();}}
  internal bool CloseGuide(){if(Mode=="closed")return false;ClearTarget();current=empty;Mode="closed";title.Text="";body.Text="";Render();return true;}
  void Render(){bool guide=Mode=="guide",invite=Mode=="invite";open.Visible=!guide&&!invite;title.Visible=body.Visible=guide||invite;guideNav.Visible=guide;inviteNav.Visible=invite;if(guide){prev.Enabled=index>0;next.Text=L.T(index+1==current.Count?"Готово":"Далее");}}
  void ShowStep(){
   ClearTarget(false);var s=current[index];title.Text=(index+1)+" / "+current.Count+" · "+s.Title;body.Text=s.Body;Render();
   if(s.Target!=null&&!s.Target.IsDisposed&&s.Target.Visible){
    target=s.Target;oldDescription=target.AccessibleDescription;
    target.AccessibleDescription=(oldDescription??"")+" Выделено контекстной помощью: "+s.Title;
    if(focusTarget!=null)focusTarget();
   }
   var owner=FindForm();
   if(owner!=null){
    if(spotlight==null||spotlight.IsDisposed)spotlight=new HelpSpotlight(owner,this,reducedMotion);
    spotlight.SetTarget(target);
   }
  }
  void ClearTarget(){ClearTarget(true);}
  void ClearTarget(bool disposeSpotlight){
   if(disposeSpotlight&&spotlight!=null&&!spotlight.IsDisposed){spotlight.Dispose();spotlight=null;}
   if(target!=null&&!target.IsDisposed)target.AccessibleDescription=oldDescription;
   target=null;
  }
  protected override void Dispose(bool disposing){if(disposing)guard.Run("ui.help",ClearTarget,true);base.Dispose(disposing);}
 }
}
