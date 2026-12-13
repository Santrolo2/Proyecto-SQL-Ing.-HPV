'use strict';
const $ = id => document.getElementById(id);
const login=$('login'), client=$('client'), rent=$('rent'), filters=$('filters');
const money = n => n.toLocaleString('es-MX',{style:'currency',currency:'MXN'});
const date = d => [d.getFullYear(),String(d.getMonth()+1).padStart(2,'0'),String(d.getDate()).padStart(2,'0')].join('-');
const fields = form => Object.fromEntries(new FormData(form));
let rights={}, clients=[], cars=[], report=[], timer, pending;
function notify(text, error=false){
  clearTimeout(timer);
  $('message').textContent=text;
  $('message').hidden=!text;
  $('message').className=error?'error':'';
  timer=setTimeout(()=>$('message').hidden=true,error?7500:3300);
}
function request(action, data={}){
  return new Promise((resolve,reject)=>{
    pending={resolve,reject};
    window.chrome.webview.postMessage({...data,action});
  });
}
window.chrome.webview.addEventListener('message',({data})=>{
  if(data.error) pending.reject(new Error(data.original && data.original!==data.error ? data.error+" "+data.original : data.error));
  else pending.resolve(data.data);
});
async function run(fn){
  if(document.body.inert) return;
  document.body.inert=true;
  document.body.classList.add('busy');
  try{await fn()}catch(e){notify(e.message,true)}
  finally{document.body.inert=false;document.body.classList.remove('busy')}
}
function submit(form,fn){
  form.onsubmit=e=>{
    e.preventDefault();
    for(const input of form.querySelectorAll('input[type=text],input:not([type])')) input.value=input.value.trim();
    if(!e.submitter?.formNoValidate && !form.reportValidity()) return;
    run(()=>fn(e.submitter?.value));
  };
}
function el(tag,text){
  const node=document.createElement(tag);
  node.textContent=text??'';
  return node;
}
const movements={nummov:'Folio',fechamov:'Fecha',numcontrato:'Contrato',nomcliente:'Cliente',numeco:'Unidad',tipo_movimiento:'Tipo',monto:'Monto',estatus_contrato:'Estado'};
function cell(key,value){
  if(['monto','costo','tarifa'].includes(key)) return money(value);
  if(key.startsWith('fecha')){
    if(!value)return 'Abierto';
    const day=value.slice(0,10).split('-').reverse().join('/');
    return key==='fecha_reg'?day+' '+value.slice(11,19):day;
  }
  if(key==='estatus_contrato') return value==='A'?'Activo':'Cerrado';
  return value;
}
function table(tab,rows,cols,select,total=''){
  const wrap=$(tab).querySelector('.list');
  const pages=Math.max(1,Math.ceil(rows.length/8));
  function render(page){
    const grid=el('table'), head=grid.createTHead().insertRow(), body=grid.createTBody();
    for(const title of Object.values(cols)) head.append(el('th',title));
    for(const row of rows.slice(page*8,page*8+8)){
      const tr=body.insertRow();
      for(const key of Object.keys(cols)) tr.append(el('td',cell(key,row[key])));
      if(select){
        tr.tabIndex=0;
        tr.onclick=()=>{
          body.querySelector('.selected')?.classList.remove('selected');
          tr.classList.add('selected');
          select(row);
        };
        tr.onkeydown=e=>{if(e.key==='Enter')tr.click()};
      }
    }
    wrap.replaceChildren(grid);
    if(!rows.length){
      const empty=el('div','Sin registros para mostrar.');
      empty.className='empty';
      wrap.append(empty);
    }
    const bar=el('div'), prev=el('button','‹'), next=el('button','›');
    bar.className='summary';
    prev.disabled=page===0;next.disabled=page+1===pages;
    prev.onclick=()=>render(page-1);next.onclick=()=>render(page+1);
    bar.append(el('span','Registros · '+rows.length+total),prev,el('b','Página '+(page+1)+' de '+pages),next);
    wrap.append(bar);
  }
  render(0);
}
const tabs=[...document.querySelectorAll('nav button')];
login.auth.onchange=()=>{
  const saved=login.auth.value==='guardada';
  const windows=login.auth.value==='windows';
  $('localLogin').hidden=!saved;
  $('manualLogin').hidden=saved;
  login.perfil.disabled=!saved;
  for(const field of $('manualLogin').querySelectorAll('select,input'))field.disabled=saved;
  login.user.disabled=login.password.disabled=windows||saved;
  login.user.value=login.password.value='';
  login.user.placeholder=windows?'Cuenta actual de Windows':'Selecciona o escribe tu usuario';
};
login.auth.onchange();
login.provider.onchange=login.server.oninput=()=>{
  const odbc=login.provider.value==='1';
  $('serverLabel').textContent=odbc?'Servidor o DSN=nombre':'Servidor';
  login.instance.readOnly=odbc && /^dsn=/i.test(login.server.value);
  if(login.instance.readOnly || (login.server.value!=='(localdb)' && login.instance.value==='MSSQLLocalDB'))login.instance.value='';
  if(login.server.value==='(localdb)'&&!login.instance.value)login.instance.value='MSSQLLocalDB';
};
submit(login,async()=>{
  const input=fields(login);
  login.password.value='';
  const {cuenta,permisos,baseDatos}=await request('login',input);
  rights=permisos;
  for(const b of tabs)b.hidden=!rights[b.dataset.tab];
  client.hidden=!rights.detalle;
  $('search').placeholder=rights.detalle?'Buscar cliente o licencia':'Buscar por ID o nombre';
  $('maintain').hidden=!rights.abrir;
  $('finish').hidden=!rights.cerrar;
  const provider=input.auth==='guardada'?'SQL Server':login.provider.selectedOptions[0].text.split(' · ')[0];
  $('account').textContent=cuenta+'\n'+baseDatos+' · '+provider;
  $('access').hidden=true;$('workspace').hidden=false;
  await openTab(tabs.find(b=>!b.hidden).dataset.tab);
});
$('logout').onclick=()=>run(async()=>{await request('logout');location.reload()});
for(const b of tabs)b.onclick=()=>run(()=>{notify('');return openTab(b.dataset.tab)});
async function openTab(tab){
  for(const b of tabs){
    b.classList.toggle('active',b.dataset.tab===tab);
    $(b.dataset.tab).hidden=b.dataset.tab!==tab;
  }
  $(tab).querySelector('.list').replaceChildren();
  if(tab==='inventario'){
    table(tab,await request('inventory'),{numeco:'Unidad',marca:'Marca',modelo:'Modelo'});
  }else if(tab==='bitacora'){
    table(tab,await request('audit'),{fecha_reg:'Fecha y hora',tabla_afectada:'Tabla',accion:'Acción',referencia:'Referencia'});
  }else if(tab==='catalogo'){
    client.reset();
    $('search').value='';
    clients=await request('clients');
    showClients();
  }else if(tab==='reporte')await refreshReport();
  else if(tab==='taller'){
    const data=await request('service');
    options($('maintain').eco,data.cars);
    const abiertos=data.rows.filter(r=>!r.fechafin).map(r=>({id:r.idmanto,label:'#'+r.idmanto+' · '+r.numeco+' · '+r.descripcion}));
    options($('finish').folio,abiertos);
    $('finish').querySelector('button').disabled=!abiertos.length;
    table(tab,data.rows,{idmanto:'Folio',numeco:'Unidad',fechaini:'Inicio',fechafin:'Fin',descripcion:'Descripción',costo:'Costo'});
  }else{
    rent.reset();
    const data=await request('options');
    cars=data.cars;
    options(rent.cliente,data.clients);options(rent.empleado,data.staff);options(rent.eco,cars);
    options(rent.sucursal,data.branches);
    syncBranch();
    quote();
    $('recent').textContent=rights.reporte?'Movimientos recientes':'Vehículos disponibles';
    if(!rights.reporte)return table(tab,cars,{label:'Unidad y sucursal',tarifa:'Tarifa diaria'});
    table(tab,(await request('report',{desde:'',hasta:'',tipo:'',texto:''})).slice(0,8),movements);
  }
}
function enableEdit(selected){
  client.querySelector('[value=add]').disabled=selected||!rights.alta;
  client.querySelector('[value=edit]').disabled=!selected||!rights.cambio;
  client.querySelector('[value=delete]').disabled=!selected||!rights.baja;
  $('clientTitle').textContent=selected?'Cliente seleccionado · '+client.clave.value:'Clientes registrados';
}
client.onreset=()=>{
  client.clave.value='';
  $('catalogo').querySelector('.selected')?.classList.remove('selected');
  enableEdit(false);
};
function showClients(){
  const text=$('search').value.toLowerCase();
  const rows=clients.filter(r=>[r.clave,r.nomcompleto,r.licencia].join(' ').toLowerCase().includes(text));
  const columns={clave:'ID',nomcompleto:'Nombre completo'};
  if(!rights.detalle)return table("catalogo",rows,columns);
  Object.assign(columns,{genero:'Género',edad:'Edad',licencia:'Licencia',telefono:'Teléfono',email:'Correo'});
  table('catalogo',rows,columns,row=>{
    for(const input of client.querySelectorAll('[name]')) input.value=String(row[input.name]??'').split('T00:00:00')[0];
    enableEdit(true);
  });
}
$('search').oninput=()=>{client.reset();showClients()};
submit(client,async action=>{
  if(action==='delete'&&!confirm('¿Eliminar al cliente '+client.clave.value+' · '+client.nombre.value+'?'))return;
  notify(await request(action,fields(client)));
  await openTab('catalogo');
});
function options(select,rows){
  select.replaceChildren(...rows.map(row=>new Option(row.label,row.id)));
  if(!rows.length)select.add(new Option('Sin opciones disponibles',''));
}
const tomorrow=new Date();
tomorrow.setDate(tomorrow.getDate()+1);
rent.inicio.defaultValue=date(new Date());
rent.fin.defaultValue=date(tomorrow);
for(const input of document.querySelectorAll('input[type=date]')){
  input.min='1900-01-01';input.max='2079-06-06';
}
function quote(){
  const car=cars.find(c=>c.id===rent.eco.value);
  const days=Math.max(1,(rent.fin.valueAsNumber-rent.inicio.valueAsNumber)/86400000);
  rent.fin.min=rent.inicio.value;
  const total=car&&days?car.tarifa*days:0;
  rent.pago.max=total;
  $('quote').textContent=car?'Renta estimada · '+money(total):'Sin vehículos disponibles';
  rent.querySelector('button').disabled=!car;
}
function syncBranch(){
  const car=cars.find(c=>c.id===rent.eco.value);
  if(car)rent.sucursal.value=car.numsuc;
}
rent.eco.onchange=syncBranch;
rent.oninput=quote;
rent.onreset=()=>setTimeout(()=>{syncBranch();quote()});
for(const [id,tab] of [['rent','renta'],['maintain','taller'],['finish','taller']]){
  submit($(id),async()=>{
    const data=fields($(id));
    const summary=id==='rent'
      ? 'Registrar renta de '+data.eco+' para cliente '+data.cliente+' en sucursal '+data.sucursal+' del '+data.inicio+' al '+data.fin+' con anticipo de '+money(Number(data.pago))
      : id==='finish'?'Finalizar mantenimiento #'+data.folio+' por '+money(Number(data.costo))
      : 'Registrar mantenimiento de '+data.eco+' · '+data.descripcion;
    if(!confirm('¿'+summary+'?'))return;
    notify(await request(id,data));
    $(id).reset();
    await openTab(tab);
  });
}
filters.desde.onchange=()=>filters.hasta.min=filters.desde.value;
async function refreshReport(){
  $('export').disabled=true;
  report=await request('report',fields(filters));
  const cents=report.reduce((sum,row)=>sum+Math.round(row.monto*100)*(row.tipo_movimiento==='PAGO'?-1:1),0);
  table('reporte',report,movements,null,'   |   Cargos y multas menos pagos · '+money(cents/100)+' MXN');
  $('export').disabled=!report.length;
}
submit(filters,refreshReport);
$('export').onclick=()=>run(async()=>{
  const rows=report.map(r=>Object.keys(movements).map(k=>k==='monto'?r[k]:cell(k,r[k])));
  const safe=value=>'"'+String(value).replace(/^\s*[=+\-@]/,"'$&").replaceAll('"','""')+'"';
  const csv=[Object.values(movements),...rows].map(row=>row.map(safe).join(',')).join('\r\n');
  notify(await request('export',{csv}));
});
