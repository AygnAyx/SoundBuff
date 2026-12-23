export async function micPermission(){
  try{return (await navigator.permissions.query({name:'microphone'})).state;}
  catch{return 'prompt';}
}
export async function inputs(){
  if(!navigator.mediaDevices)return [];
  const all=await navigator.mediaDevices.enumerateDevices();
  return all.filter(d=>d.kind==='audioinput'&&d.deviceId&&!['default','communications'].includes(d.deviceId));
}
export async function openMic(deviceId=''){
  if(!navigator.mediaDevices?.getUserMedia)throw new DOMException('Media devices unavailable','NotSupportedError');
  const get=id=>navigator.mediaDevices.getUserMedia({audio:id?{deviceId:{exact:id}}:true,video:false});
  try{return await get(deviceId);}
  catch(error){
    // A missing Windows default can coexist with working physical inputs.
    if(deviceId||!['NotReadableError','AbortError','NotFoundError'].includes(error.name))throw error;
    const list=await inputs().catch(()=>[]);
    if(list.length===1)return get(list[0].deviceId);
    throw error;
  }
}
export function micMessage(error,permission){
  switch(error.name){
    case 'NotAllowedError':case 'SecurityError':
      if(/system|os permission/i.test(error.message))return 'Windows mikrofon erişimini engelledi. Ayarlar → Gizlilik ve güvenlik → Mikrofon bölümünde masaüstü uygulamalarının erişimini kontrol et.';
      return permission==='denied'?'Chrome mikrofon erişimini engelliyor. Mikrofon ayarlarında SoundBuff için engeli kaldır, ardından yeniden dene.':'Mikrofon erişimi onaylanmadı. Chrome izin isteğini ve Windows mikrofon erişimini kontrol et.';
    case 'NotFoundError':case 'DevicesNotFoundError':return 'Kullanılabilir mikrofon bulunamadı. Bir mikrofon bağla veya Windows ses girişini kontrol et.';
    case 'OverconstrainedError':return 'Seçilen mikrofon bağlı değil. Başka bir giriş seç.';
    case 'NotReadableError':case 'TrackStartError':case 'AbortError':return 'Mikrofon açılamadı. Girişi kullanan diğer uygulamaları veya Windows giriş aygıtını kontrol et. Başka bir mikrofon seçebilirsin.';
    default:return 'Mikrofon başlatılamadı ('+error.name+').';
  }
}