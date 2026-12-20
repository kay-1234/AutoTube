const japan=new Intl.DateTimeFormat('ja-JP',{timeZone:'Asia/Tokyo',month:'numeric',day:'numeric',hour:'2-digit',minute:'2-digit',hourCycle:'h23'});
export const localTime=value=>japan.format(new Date(value));
export const count=value=>value==null?'未観測':value.toLocaleString('ja-JP')+'回';
export function change(growth){
  if(growth?.delta==null) return growth?.status==='first'?'初回観測':'未観測';
  const seconds=growth.seconds;
  const span=(seconds>=60?Math.floor(seconds/60)+'分':'')+(seconds%60?(seconds%60).toFixed(1).replace(/\.0$/,'')+'秒':'');
  return (growth.status==='correction'?'訂正 · ':'')+span+'で'+(growth.delta>0?'＋':'')+count(growth.delta);
}
