using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace Rockmen {
public sealed class AsaRconWindow:Form {
 readonly Instance i;readonly TextBox password,command,output;
 readonly Button test,players,save,exit,send;readonly Label status;
 bool busy;AsaLocalRcon.Endpoint saved;DateTime savedAt;
 public AsaRconWindow(Instance instance){i=instance;var frame=DialogLayout.Frame(this,"Локальная консоль ARK","Подключение только к уже работающему RCON на 127.0.0.1, если его порт принадлежит именно этому ASA. CoopHarbor не включает RCON, не открывает порты, не меняет сеть.",940,720);
 var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=7};grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));frame.Controls.Add(grid,0,2);
 status=Theme.Label("Проверьте уже настроенный локальный RCON. Если его нет, сохраните и завершите игру штатными внутриигровыми командами.",11);status.MaximumSize=new Size(850,0);grid.Controls.Add(status,0,0);
 var creds=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};creds.Controls.Add(Theme.Label("Пароль RCON",10,true));password=Theme.Box("",true);password.MaxLength=128;password.Width=310;password.Dock=DockStyle.None;creds.Controls.Add(password);creds.Controls.Add(Theme.Button("Использовать пароль профиля",(o,e)=>{password.Text=i.Settings.Admin;}));grid.Controls.Add(creds,0,1);
 var buttons=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=true};
 test=Theme.Button("Проверить авторизацию",(o,e)=>Execute(null));players=Theme.Button("Список игроков",(o,e)=>Execute("ListPlayers"));save=Theme.Button("Сохранить мир",(o,e)=>{if(Theme.Confirm(this,"Отправить SaveWorld только выбранной локальной ASA?"))Execute("SaveWorld");});exit=Theme.Button("Штатно завершить",(o,e)=>{if(saved==null||DateTime.UtcNow-savedAt>TimeSpan.FromMinutes(3)){saved=null;exit.Enabled=false;status.Text="Сначала заново подтвердите сохранение.";return;}if(Theme.Confirm(this,"Мир подтвердил команду SaveWorld. Отправить DoExit выбранной карте? Игроки отключатся. Процесс не будет завершён принудительно."))Execute("DoExit");});exit.Enabled=false;buttons.Controls.AddRange(new Control[]{test,players,save,exit});grid.Controls.Add(buttons,0,2);
 var cmdRow=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,WrapContents=false};command=Theme.Box("");command.Width=550;command.Dock=DockStyle.None;command.MaxLength=1024;send=Theme.Button("Выполнить другую команду",(o,e)=>{string text=command.Text.Trim();if(text.Length==0)return;string low=text.ToLowerInvariant();if(low.Contains("doexit")||low=="quit"||low=="exit"||low=="shutdown"){status.Text="Для завершения сначала используйте «Сохранить мир», затем отдельную кнопку остановки.";return;}if(Theme.Confirm(this,"Выполнить игровую административную команду:\n"+text+"\n\nОна может изменить мир или затронуть игроков. Продолжить только если вы знаете её назначение?"))Execute(text);});cmdRow.Controls.Add(command);cmdRow.Controls.Add(send);grid.Controls.Add(cmdRow,0,3);
 grid.Controls.Add(Theme.Label("Ответ сервера (первый подтверждённый пакет):",10,true),0,4);output=DialogLayout.Area("",true);grid.Controls.Add(output,0,5);
 grid.Controls.Add(Theme.Label("Проверка авторизации сама не запускает игровые команды. Ответ SaveWorld не заменяет проверенную резервную копию. Сетевой пароль не сохраняется.",10),0,6);
 var foot=DialogLayout.Footer(frame);foot.Controls.Add(Theme.Button("Закрыть",(o,e)=>Close()));FormClosing+=(o,e)=>{if(busy){e.Cancel=true;status.Text="Дождитесь окончания команды или её тайм-аута. Пароль не записывается.";}};FormClosed+=(o,e)=>password.Clear();
 }
 void Busy(bool on){busy=on;test.Enabled=players.Enabled=save.Enabled=send.Enabled=password.Enabled=command.Enabled=!on;exit.Enabled=!on&&saved!=null;UseWaitCursor=on;}
 async void Execute(string cmd){if(busy)return;string secret=password.Text;AsaLocalRcon.Endpoint endpoint=null;Busy(true);try{
  endpoint=await Task.Run(()=>AsaLocalRcon.Probe(new Instance(i.Root)));
  if(cmd=="DoExit"&&(saved==null||endpoint.Pid!=saved.Pid||endpoint.Started!=saved.Started||endpoint.Port!=saved.Port)){saved=null;throw new IOException("Сервер изменился после подтверждения сохранения. Повторите SaveWorld.");}
  status.Text="Подтверждён локальный владелец порта. Ожидаю ответ RCON...";
  string response="";Exception sendError=null;try{response=await Task.Run(()=>AsaLocalRcon.Run(new Instance(i.Root),endpoint,secret,cmd));}catch(Exception e){sendError=e;}
  if(cmd=="DoExit"){saved=null;var ep=endpoint;bool ended=await Task.Run(()=>{for(int n=0;n<40;n++){if(AsaLocalRcon.ProcessEnded(ep))return true;Thread.Sleep(750);}return false;});if(ended){status.Text="Процесс выбранной ASA завершился. Проверьте native save и резервную копию.";output.Text=Redact(response,secret);return;}if(sendError!=null)throw sendError;status.Text="Команда отправлена, но процесс не подтвердил завершение за 30 секунд. Никакого принудительного выхода.";output.Text=Redact(response,secret);return;}
  if(sendError!=null)throw sendError;
  output.Text=Redact(response,secret);if(cmd=="SaveWorld"){saved=AsaLocalRcon.SaveAcknowledged(response)?endpoint:null;savedAt=DateTime.UtcNow;status.Text=saved!=null?"Сервер сообщил World Saved; теперь доступна штатная остановка.":"Команда подтверждена пакетом RCON, но явного World Saved нет. Сервер не остановлен.";}
  else status.Text=cmd==null?"Авторизация успешна. Никаких команд не отправлялось.":"Получен ответ на команду.";
 }catch(Exception e){status.Text=Redact(e.Message,secret);output.Text="";}finally{secret=null;if(!IsDisposed)Busy(false);}}
 string Redact(string s,string secret){if(s==null)return "";s=Safe.Clean(s,i.Settings);return String.IsNullOrEmpty(secret)?s:s.Replace(secret,"[скрыто]");}
}
}