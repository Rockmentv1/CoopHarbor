namespace CoopHarbor.CrossPlatform;
static class WebUi {
 public const string Html="""
<!doctype html><html lang="ru"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>CoopHarbor CrossPlatform</title><link rel="stylesheet" href="/app.css"></head><body>
<header><h1>CoopHarbor</h1><p>Кроссплатформенное ядро · предварительный план</p></header>
<main><aside><h2>Платформа</h2><p id="platform">Проверяем…</p><p><a href="/api/diagnostics" download>Скачать отчёт диагностики (JSON)</a></p><details><summary>Настройки · Обновления</summary><button id="update" type="button">Проверить обновления</button><p id="update-result">Проверка только по нажатию. Ничего не устанавливается.</p></details><p class="notice">Только планирование. Запуск игр, скачивание, запись миров и изменение сети пока отключены.</p></aside><section>
<h2>Подготовить сервер Linux</h2><form id="plan"><label>Игра<select id="game"><option value="valheim">Valheim</option><option value="7dtd">7 Days to Die</option><option value="pz">Project Zomboid</option><option value="asa">ARK: Survival Ascended</option></select></label>
<label>Имя мира<input id="world" value="Friends" maxlength="40" required></label><label>Папка на хосте<input id="root" value="/srv/coopharbor" required></label>
<label>Платформа хоста<select id="target"><option value="linux-x64">Linux x64</option><option value="linux-arm64">Linux ARM64</option><option value="osx-arm64">macOS ARM64</option><option value="osx-x64">macOS x64</option><option value="windows-x64">Windows x64 (отдельный CoopHarbor)</option></select></label>
<label>Порт (необязательно)<input id="port" type="number" min="1024" max="65535"></label><button type="submit">Проверить план</button></form>
<h2>Результат</h2><pre id="result">Выберите параметры.</pre></section></main>
<footer>Локальный интерфейс. Для удалённого просмотра используйте SSH-туннель, не открывайте этот порт в Интернет. Диагностика хранится в памяти (последние 100 событий), не отправляется автоматически.</footer><script src="/app.js"></script></body></html>
""";
 public const string Css="""
:root{color-scheme:light;--bg:#f0f3f7;--card:#fff;--ink:#263243;--blue:#254d7c;--line:#d1dce9}*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--ink);font:16px system-ui,sans-serif}header,footer{padding:18px 5%;background:#e4eaf1}h1{color:var(--blue);font-size:30px;margin:0}header p{margin:6px 0}main{display:grid;grid-template-columns:260px minmax(0,1fr);gap:20px;max-width:1180px;margin:24px auto;padding:0 20px}aside,section{background:var(--card);border:1px solid var(--line);border-radius:8px;padding:20px}label{display:block;margin:12px 0;font-weight:600}input,select{display:block;font:inherit;width:100%;margin-top:5px;border:1px solid #8499af;padding:10px;border-radius:4px;background:white;color:var(--ink)}button{background:var(--blue);color:white;border:0;border-radius:4px;padding:12px 20px;font:inherit;font-weight:700;cursor:pointer}pre{white-space:pre-wrap;overflow-wrap:anywhere;background:var(--bg);padding:16px;font:13px ui-monospace,monospace}.notice{border-left:4px solid var(--blue);padding-left:12px}@media(max-width:720px){main{grid-template-columns:1fr}}
""";
 public const string Js="""
'use strict';const by=id=>document.getElementById(id);
by('update').addEventListener('click',async()=>{by('update').disabled=true;try{const r=await fetch('/api/update-check',{method:'POST',credentials:'same-origin'});const x=await r.json();by('update-result').textContent=x.message+(x.available?' Версия: '+x.available:'');}catch{by('update-result').textContent='Не удалось проверить GitHub.';}finally{by('update').disabled=false;}});
fetch('/api/status',{credentials:'same-origin'}).then(r=>r.json()).then(x=>{by('platform').textContent=x.platform.os+' / '+x.platform.architecture+' · '+x.platform.role;}).catch(()=>{by('platform').textContent='Локальный сервис недоступен';});
by('plan').addEventListener('submit',async e=>{e.preventDefault();const p={game:by('game').value,world:by('world').value,root:by('root').value,target:by('target').value,port:by('port').value?Number(by('port').value):null};try{const r=await fetch('/api/plan',{method:'POST',credentials:'same-origin',headers:{'Content-Type':'application/json'},body:JSON.stringify(p)});const x=await r.json();by('result').textContent=JSON.stringify(x,null,2);}catch{by('result').textContent='Не удалось получить план.';}});
""";
}
