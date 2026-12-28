using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Rockmen {
 // UI is on demand. No updater thread or network request exists during server startup.
 internal static class UpdateCenter {
  internal static void Show(IWin32Window owner){
   using(var d=new UpdateWindow(UpdateFeed.Check,UpdateFeed.Download,StartVerified,true)){
    var parent=owner as Form;if(parent!=null&&!parent.ShowInTaskbar&&parent.Location.X < -30000){d.StartPosition=FormStartPosition.Manual;d.Location=new Point(-32000,-32000);d.ShowInTaskbar=false;}
    d.ShowDialog(owner);
   }
  }
  static void StartVerified(string path,UpdateFeed.Offer o){
   using(var locked=UpdateFeed.OpenVerified(path,o)){
    // Direct executable; only an optional validated install directory, no user settings in argv.
    string oldDir=Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar);
    string arg=File.Exists(Path.Combine(oldDir,"rockmen-install.marker"))?
      UpdateHandoff.UpgradeArguments(oldDir,UpdateFeed.Installed().ToString()):"";
    var p=Process.Start(new ProcessStartInfo(path,arg){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(path)});
    if(p==null)throw new IOException("Не удалось запустить мастер.");p.Dispose();
   }
  }
 }
 internal sealed class UpdateWindow:Form {
  readonly Func<CancellationToken,UpdateFeed.Offer> lookup;
  readonly Func<UpdateFeed.Offer,CancellationToken,string> download;
  readonly Action<string,UpdateFeed.Offer> launch;
  readonly bool confirmLaunch;readonly CancellationTokenSource stop=new CancellationTokenSource();
  internal readonly Button action;internal readonly Label state;
  UpdateFeed.Offer offer;string staged;bool busy,closed,opened;internal int Phase {get;private set;}
  internal UpdateWindow(Func<CancellationToken,UpdateFeed.Offer> q,Func<UpdateFeed.Offer,CancellationToken,string> d,Action<string,UpdateFeed.Offer> l,bool ask){
   lookup=q;download=d;launch=l;confirmLaunch=ask;
   Text="Обновление CoopHarbor";ClientSize=new Size(572,231);FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;StartPosition=FormStartPosition.CenterParent;
   Font=new Font("Segoe UI",10);var heading=new Label{Text="Обновления приложения",Location=new Point(20,14),Size=new Size(534,34),Font=new Font("Segoe UI",16,FontStyle.Bold)};
   var origin=new Label{Text="Источник: GitHub · Rockmentv1/CoopHarbor · стабильные выпуски Windows",Location=new Point(20,55),Size=new Size(532,45)};
   state=new Label{Location=new Point(20,101),Size=new Size(532,72),Text="Готов к проверке."};state.AccessibleName="Состояние проверки";
   action=new Button{Text="Проверить",Location=new Point(20,181),Size=new Size(348,36)};action.Name="UpdateAction";action.Click+=async(s,e)=>await Act();
   var close=new Button{Text="Закрыть",Location=new Point(380,181),Size=new Size(172,36),DialogResult=DialogResult.Cancel};
   Controls.AddRange(new Control[]{heading,origin,state,action,close});CancelButton=close;
   Shown+=async(s,e)=>{if(!opened){opened=true;await Act();}};
   FormClosing+=(s,e)=>{closed=true;stop.Cancel();};FormClosed+=(s,e)=>{if(!busy)stop.Dispose();};
  }
  void Set(int n,string s,string button){if(closed)return;Phase=n;state.Text=s;action.Text=button;}
  void RecordFailure(Exception error){if(!closed&&confirmLaunch)try{DiagnosticReport.Record("fault","update",null,error);}catch{/* Diagnostics must not break recovery. */}}
  async Task Act(){
   if(closed||busy)return;busy=true;action.Enabled=false;
   try{
    if(Phase==0){
     state.Text="Проверяю последнюю стабильную версию на GitHub…";offer=await Task.Run(()=>lookup(stop.Token));
     if(offer==null)Set(0,"Новая версия не требуется.","Проверить ещё раз");
     else Set(1,"Доступна "+offer.Tag+" ("+(offer.Size/1048576.0).ToString("0.0")+" МиБ). Файлы текущей версии и серверов не меняются.","Скачать и проверить");
    }else if(Phase==1){
     state.Text="Загружаю и сверяю SHA-256 со списком релиза и данными GitHub…";staged=await Task.Run(()=>download(offer,stop.Token));
     Set(2,"Установщик проверен. Мастер откроется отдельно; установка начинается только по твоей команде.","Открыть мастер установки");
    }else if(Phase==2){
     if(confirmLaunch&&MessageBox.Show(this,"Открыть мастер "+offer.Tag+"? Выбери новую папку программы. В мастере можно отдельно согласиться подключить прежнюю папку серверов и перенести настройки установленной копии. Миры не копируются и не удаляются.","Установить обновление",MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
     // Host lifetime is independent. Never exit or restart this process from the updater.
     launch(staged,offer);Set(3,"Мастер открыт. Это не подтверждение установки. Текущая версия остаётся доступной.","Мастер открыт");
    }
   }catch(UpdateFeed.Absent){Set(0,"Публичный выпуск недоступен. Возможно, репозиторий ещё не опубликован.","Проверить ещё раз");}
    catch(OperationCanceledException){if(!closed)Set(0,"Проверка отменена.","Проверить ещё раз");}
    catch(WebException err){RecordFailure(err);Set(0,"Не удалось связаться с GitHub. Проверь интернет и повтори позже. Установка не выполнялась.","Повторить проверку");}
    catch(Exception err){RecordFailure(err);Set(0,"Проверка или запуск мастера не удались. Непроверенные файлы не устанавливаются. Текущая версия не изменена.","Повторить проверку");}
   finally{busy=false;if(!closed)action.Enabled=Phase!=3;else stop.Dispose();}
  }
 }
}