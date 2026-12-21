let csrf;
export function localFetch(path,options={}){
  if(new URL(path,location.href).origin!==location.origin)throw new Error('Local only');
  return fetch(path,{...options,headers:{...options.headers,'X-CSRF':csrf}});
}
export async function session(password){
  const r=await fetch('/sessions',password===undefined?{}:{method:'POST',
    headers:{'Content-Type':'application/json','X-Login':'1'},body:JSON.stringify({password})});
  if(!r.ok)return false;
  csrf=(await r.json()).csrf;
  return true;
}
