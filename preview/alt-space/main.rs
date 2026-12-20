#![cfg_attr(target_os="windows",windows_subsystem="windows")]
mod catalog;
#[cfg(not(target_os="windows"))]
fn main() {}
#[cfg(target_os="windows")]
mod win {
    use crate::catalog::{self,Entry};
    use std::{cell::RefCell,ffi::c_void,fs,io::{Read,Write},path::PathBuf,ptr,time::{SystemTime,UNIX_EPOCH}};
    type Handle=*mut c_void;
    type H=Handle;
    const N:H=ptr::null_mut();
    type W=usize;type L=isize;
    type Proc=unsafe extern "system" fn(H,u32,W,L)->L;
    type WinEventProc=unsafe extern "system" fn(H,u32,H,i32,i32,u32,u32);
    #[repr(C)] struct Point {x:i32,y:i32}
    #[repr(C)] struct Rect {l:i32,t:i32,r:i32,b:i32}
    #[repr(C)] struct Msg {h:H,msg:u32,w:W,l:L,time:u32,pt:Point,priv_:u32}
    #[repr(C)] struct Wc {style:u32,proc:Option<Proc>,cls:i32,extra:i32,inst:H,icon:H,cur:H,bg:H,menu:*const u16,name:*const u16}
    #[repr(C)] struct Draw {ctype:u32,cid:u32,item:u32,action:u32,state:u32,h:H,dc:H,rect:Rect,data:usize}
    #[repr(C)] struct Measure {ctype:u32,cid:u32,item:u32,width:u32,height:u32,data:usize}
    #[link(name="kernel32")]
    extern "system" {
        fn GetModuleHandleW(s:*const u16)->H;
        fn OpenProcess(access:u32, inherit:i32, pid:u32)->H;
        fn QueryFullProcessImageNameW(p:H,flags:u32,path:*mut u16,size:*mut u32)->i32;
        fn CloseHandle(h:H)->i32;
        fn SetLastError(code:u32);
        fn GetLastError()->u32;
        fn MoveFileExW(from:*const u16,to:*const u16,flags:u32)->i32;
    }
    #[link(name="user32")]
    extern "system" {
        fn RegisterClassW(wc:*const Wc)->u16;
        fn CreateWindowExW(ex:u32,cls:*const u16,title:*const u16,style:u32,x:i32,y:i32,w:i32,h:i32,parent:H,menu:H,inst:H,param:H)->H;
        fn DefWindowProcW(h:H,m:u32,w:W,l:L)->L;
        fn GetMessageW(msg:*mut Msg,h:H,a:u32,b:u32)->i32;
        fn TranslateMessage(msg:*const Msg)->i32;
        fn DispatchMessageW(msg:*const Msg)->L;
        fn SendMessageW(h:H,m:u32,w:W,l:L)->L;
        fn RegisterHotKey(h:H,id:i32,modifiers:u32,key:u32)->i32;
        fn SetWinEventHook(min:u32,max:u32,module:H,callback:Option<WinEventProc>,process:u32,thread:u32,flags:u32)->H;
        fn UnhookWinEvent(h:H)->i32;
        fn PostMessageW(h:H,m:u32,w:W,l:L)->i32;
        fn UnregisterHotKey(h:H,id:i32)->i32;
        fn GetForegroundWindow()->H;
        fn GetWindowThreadProcessId(h:H,pid:*mut u32)->u32;
        fn SetForegroundWindow(h:H)->i32;
        fn ShowWindow(h:H,cmd:i32)->i32;
        fn SetFocus(h:H)->H;
        fn SetWindowLongPtrW(h:H,i:i32,l:L)->L;
        fn CallWindowProcW(proc:Option<Proc>,h:H,m:u32,w:W,l:L)->L;
        fn GetWindowTextW(h:H,p:*mut u16,n:i32)->i32;
        fn SetWindowTextW(h:H,p:*const u16)->i32;
        fn PostQuitMessage(n:i32);
        fn MessageBoxW(h:H,t:*const u16,c:*const u16,f:u32)->i32;
        fn LoadCursorW(inst:H,name:*const u16)->H;
        fn FillRect(h:H,r:*const Rect,b:H)->i32;
        fn DrawTextW(h:H,t:*mut u16,n:i32,r:*mut Rect,f:u32)->i32;
        fn GetWindowRect(h:H,r:*mut Rect)->i32;
        fn SetWindowPos(h:H,after:H,x:i32,y:i32,w:i32,z:i32,f:u32)->i32;
    }
    #[link(name="gdi32")]
    extern "system" {
        fn CreateSolidBrush(c:u32)->H;
        fn SetTextColor(h:H,c:u32)->u32;
        fn SetBkColor(h:H,c:u32)->u32;
        fn SetBkMode(h:H,m:i32)->i32;
        fn GetStockObject(i:i32)->H;
        fn DeleteObject(h:H)->i32;
    }
    #[link(name="dwmapi")]
    extern "system" { fn DwmSetWindowAttribute(h:H,a:u32,v:*const c_void,n:u32)->i32; }
    const WM_CLOSE:u32=0x10;const WM_DESTROY:u32=2;const WM_COMMAND:u32=0x111;const WM_HOTKEY:u32=0x312;
    const WM_REFRESH_HOTKEY:u32=0x8051; const EVENT_SYSTEM_FOREGROUND:u32=3;
    const WM_CHAR:u32=0x102;const WM_KEYDOWN:u32=0x100;
    const LB_GETCURSEL:u32=0x188;const LB_SETCURSEL:u32=0x186;const LB_ADDSTRING:u32=0x180;const LB_RESETCONTENT:u32=0x184;
    const BG:u32=0x1b1817;const FIELD:u32=0x292322;const FG:u32=0xfff2f5;const LAV:u32=0xffa5b8;
    const TITLE:&str="Searchouille";const MARKER:&str="Provouille Searchouille Bridge v1";
    struct State{hwnd:H,ed:H,list:H,status:H,premiere:H,previous:Option<Proc>,previous_list:Option<Proc>,folder:PathBuf,epoch:String,entries:Vec<Entry>,shown:Vec<usize>,bg:H,field:H,accent:H}
    thread_local!{static S:RefCell<Option<State>>=const{RefCell::new(None)}; static HOTKEY:std::cell::Cell<bool>=const{std::cell::Cell::new(false)};}
    fn wide(s:&str)->Vec<u16>{s.encode_utf16().chain([0]).collect()}
    fn pathw(s:&std::path::Path)->Vec<u16>{use std::os::windows::ffi::OsStrExt;s.as_os_str().encode_wide().chain([0]).collect()}
    fn notice(t:&str) {unsafe{MessageBoxW(N,wide(t).as_ptr(),wide(TITLE).as_ptr(),0x30);}}
    fn stamp()->u128{SystemTime::now().duration_since(UNIX_EPOCH).unwrap_or_default().as_millis()}
    unsafe fn is_premiere(h:H)->bool{
        if h.is_null(){return false}
        let mut pid=0;GetWindowThreadProcessId(h,&mut pid);let p=OpenProcess(0x1000,0,pid);
        if p.is_null(){return false}
        let mut b=[0u16;32768];let mut len=b.len() as u32;
        let ok=QueryFullProcessImageNameW(p,0,b.as_mut_ptr(),&mut len)!=0;
        CloseHandle(p);
        ok&&String::from_utf16_lossy(&b[..len as usize]).rsplit('\\').next().is_some_and(|s|s.eq_ignore_ascii_case("Adobe Premiere Pro.exe"))
    }
    unsafe fn sync_hotkey(hwnd:H) {
        let eligible=is_premiere(GetForegroundWindow());
        HOTKEY.with(|registered| {
            if eligible && !registered.get() {
                registered.set(RegisterHotKey(hwnd,1,0x4000|1,0x20)!=0);
            } else if !eligible && registered.get() {
                UnregisterHotKey(hwnd,1);
                registered.set(false);
            }
        });
    }
    unsafe extern "system" fn foreground_event(_:H,_:u32,_:H,_:i32,_:i32,_:u32,_:u32) {
        // Post instead of interacting with our UI from an accessibility callback.
        let hwnd=S.try_with(|s|s.try_borrow().ok().and_then(|s|s.as_ref().map(|s|s.hwnd))).ok().flatten();
        if let Some(hwnd)=hwnd {PostMessageW(hwnd,WM_REFRESH_HOTKEY,0,0);}
    }
    unsafe fn paint_list(){
        let (edit,list)=S.with(|s|{let s=s.borrow();s.as_ref().map(|s|(s.ed,s.list)).unwrap_or((N,N))});
        if edit.is_null(){return}
        let mut t=[0u16;513];let n=GetWindowTextW(edit,t.as_mut_ptr(),t.len() as i32).max(0) as usize;
        let text=String::from_utf16_lossy(&t[..n]);
        let labels=S.with(|s|{
            let mut s=s.borrow_mut();let s=s.as_mut().unwrap();
            s.shown=catalog::search(&s.entries,&text);
            s.shown.iter().map(|i|s.entries[*i].name.clone()).collect::<Vec<_>>()
        });
        SendMessageW(list,LB_RESETCONTENT,0,0);
        for label in &labels {SendMessageW(list,LB_ADDSTRING,0,wide(label).as_ptr() as L);}
        if !labels.is_empty(){SendMessageW(list,LB_SETCURSEL,0,0);}
    }
    unsafe fn open(hwnd:H,premiere:H){
        let Some((folder,status,edit))=S.with(|s|s.borrow().as_ref().map(|s|(s.folder.clone(),s.status,s.ed)))else{return};
        let raw=fs::File::open(folder.join("catalog.tsv")).and_then(|f|{
            let mut data=String::new();
            f.take(2_000_001).read_to_string(&mut data)?;
            if data.len()>2_000_000{return Err(std::io::ErrorKind::InvalidData.into())}
            Ok(data)
        });
        let (epoch,entries)=raw.ok().and_then(|raw|catalog::parse(&raw)).unwrap_or_default();
        let status_text=if entries.is_empty(){"Ouvre le panneau Premiere et lie le dossier Bridge."}else{"↑ ↓  Sélection   ↵  Appliquer   Esc  Fermer"};
        S.with(|s|{let mut s=s.borrow_mut();let s=s.as_mut().unwrap();s.premiere=premiere;s.epoch=epoch;s.entries=entries;});
        SetWindowTextW(status,wide(status_text).as_ptr());SetWindowTextW(edit,wide("").as_ptr());
        let mut r=Rect{l:0,t:0,r:0,b:0};
        if GetWindowRect(premiere,&mut r)!=0 {
            SetWindowPos(hwnd,-1isize as H,r.l+(r.r-r.l-510)/2,r.t+(r.b-r.t-384)/3,0,0,0x0001|0x0010);
        }
        paint_list();
        ShowWindow(hwnd,5);SetForegroundWindow(hwnd);SetFocus(edit);
    }
    unsafe fn hide(){
        let pair=S.with(|s|s.borrow().as_ref().map(|s|(s.hwnd,s.premiere)));
        if let Some((h,p))=pair{ShowWindow(h,0);if !p.is_null(){SetForegroundWindow(p);}}
    }
    unsafe fn submit(){
        let list=S.with(|s|s.borrow().as_ref().map(|s|s.list).unwrap_or(N)); if list.is_null(){return}
        let pos=SendMessageW(list,LB_GETCURSEL,0,0); if pos<0{hide();return}
        let found=S.with(|s|{
            let s=s.borrow();let s=s.as_ref()?;
            Some((s.folder.clone(),s.epoch.clone(),s.entries[*s.shown.get(pos as usize)?].id.clone(),s.status))
        });
        let Some((folder,epoch,id,status))=found else{return};
        let result=(||->std::io::Result<()>{
            let tmp=folder.join(format!("apply-{}-{}.tmp",std::process::id(),stamp()));let dst=folder.join("apply.req");
            let mut f=fs::OpenOptions::new().create_new(true).write(true).open(&tmp)?;
            let written=writeln!(f,"PV1\t{}\t{}\t{}",epoch,stamp(),catalog::encode(&id));drop(f);
            if let Err(e)=written{let _=fs::remove_file(&tmp);return Err(e)}
            if MoveFileExW(pathw(&tmp).as_ptr(),pathw(&dst).as_ptr(),1)==0{let e=std::io::Error::last_os_error();let _=fs::remove_file(tmp);return Err(e)}
            Ok(())
        })();
        if result.is_ok() { hide(); }
        else {SetWindowTextW(status,wide("Écriture refusée dans le dossier Bridge.").as_ptr());}
    }
    unsafe extern "system" fn edit_proc(h:H,m:u32,w:W,l:L)->L{
        if m==WM_KEYDOWN {
            if w==27 {hide();return 0}
            if w==13 {submit();return 0}
            if w==40||w==38{
                let (list,count)=S.with(|s|{let s=s.borrow();s.as_ref().map(|s|(s.list,s.shown.len())).unwrap_or((N,0))});
                if count>0 {let i=SendMessageW(list,LB_GETCURSEL,0,0).max(0);let d=if w==40{1}else{-1};SendMessageW(list,LB_SETCURSEL,(i+d).rem_euclid(count as isize) as usize,0);}
                return 0
            }
        }
        if m==WM_CHAR&&(w==13||w==27){return 0}
        let p=S.with(|s|s.borrow().as_ref().and_then(|s|if s.list==h{s.previous_list}else{s.previous}));
        CallWindowProcW(p,h,m,w,l)
    }
    unsafe extern "system" fn proc(h:H,m:u32,w:W,l:L)->L{
        match m{
            WM_REFRESH_HOTKEY=>{sync_hotkey(h);return 0},
            WM_HOTKEY=>{let front=GetForegroundWindow(); if w==1&&is_premiere(front){open(h,front)} return 0},
            WM_COMMAND=>{
                let id=w&0xffff;let notification=(w>>16)&0xffff;
                if id==2&&notification==0x300{paint_list();return 0;}
                if id==3&&notification==2{submit();return 0;}
            }
            WM_CLOSE=>{hide();return 0},
            WM_DESTROY=>{UnregisterHotKey(h,1);PostQuitMessage(0);return 0},
            0x2c=>{if l!=0 && w==3 {(*(l as *mut Measure)).height=22;return 1}},
            0x2b=>{if l!=0 && w==3 {
                let d=&mut *(l as *mut Draw);
                let opt=S.with(|s|{
                    let s=s.borrow();let s=s.as_ref()?;
                    let e=s.shown.get(d.item as usize).and_then(|i|s.entries.get(*i)).cloned();
                    Some((s.field,s.accent,e))
                });
                if let Some((field,accent,entry))=opt{
                    let selected=d.state&1!=0;
                    FillRect(d.dc,&d.rect,if selected{accent}else{field});
                    if let Some(e)=entry {
                        let mut label=wide(&e.name);let mut tag=wide(match e.kind.as_str(){"preset"=>"PRESET","audio"=>"AUDIO",_=>"VIDÉO"});
                        let mut rr=Rect{l:d.rect.l+7,t:d.rect.t,r:d.rect.r-62,b:d.rect.b};
                        SetBkMode(d.dc,1);SetTextColor(d.dc,if selected{BG}else{FG});
                        DrawTextW(d.dc,label.as_mut_ptr(),-1,&mut rr,0x20|0x04|0x0800|0x8000);
                        rr.l=d.rect.r-62;rr.r=d.rect.r-8;
                        SetTextColor(d.dc,if selected{BG}else{LAV});
                        DrawTextW(d.dc,tag.as_mut_ptr(),-1,&mut rr,0x20|0x04|0x02|0x0800);
                    }
                }
                return 1
            }},
            0x133|0x134|0x138=>{
                let brushes=S.with(|s|s.borrow().as_ref().map(|s|(s.bg,s.field)));
                if let Some((bg,field))=brushes{
                    SetTextColor(w as H,FG);SetBkColor(w as H,if m==0x138 {BG}else{FIELD});
                    return if m==0x138 { bg as L } else { field as L };
                }
            },
            _=>{}
        }
        DefWindowProcW(h,m,w,l)
    }
    pub unsafe fn run(){
        let Some(home)=std::env::var_os("LOCALAPPDATA")else{notice("Le dossier LOCALAPPDATA est introuvable.");return};
        let folder=PathBuf::from(home).join("Provouille").join("Bridge");
        if fs::create_dir_all(&folder).and_then(|()|fs::write(folder.join("provouille-bridge.marker"),MARKER)).is_err(){
            notice("Impossible de préparer %LOCALAPPDATA%\\Provouille\\Bridge.");return
        }
        let inst=GetModuleHandleW(ptr::null());let class=wide("BavouilleSearchouille");
        let bg=CreateSolidBrush(BG);let field=CreateSolidBrush(FIELD);let accent=CreateSolidBrush(LAV);
        let wc=Wc{style:0,proc:Some(proc),cls:0,extra:0,inst,icon:N,cur:LoadCursorW(N,32512usize as *const u16),bg,menu:ptr::null(),name:class.as_ptr()};
        if RegisterClassW(&wc)==0{notice("Impossible de créer la palette.");return}
        let hwnd=CreateWindowExW(0x80|0x08,class.as_ptr(),wide(TITLE).as_ptr(),0x80000000|0x00c00000|0x80000,340,220,510,384,N,N,inst,N);
        if hwnd.is_null(){notice("Impossible d’ouvrir la palette.");return}
        let child=|kind:&str,label:&str,id:usize,x,y,w,z,style:u32|CreateWindowExW(0,wide(kind).as_ptr(),wide(label).as_ptr(),0x50000000|style,x,y,w,z,hwnd,id as H,inst,N);
        let ed=child("EDIT","",2,12,10,470,27,0x80|0x00800000);
        let list=child("LISTBOX","",3,12,45,470,265,0x00200000|0x0100|0x0040|0x0010|0x0001);
        let status=child("STATIC","",4,12,314,470,20,0);
        if ed.is_null()||list.is_null()||status.is_null(){notice("Interface Windows indisponible.");return}
        for c in [ed,list,status]{SendMessageW(c,0x0030,GetStockObject(17) as W,1);}
        SendMessageW(ed,0x00c5,512,0);
        SendMessageW(ed,0x1501,0,wide("Effet ou preset…").as_ptr() as L);
        SetLastError(0);
        let previous=SetWindowLongPtrW(ed,-4,edit_proc as *const () as L);
        if previous==0 && GetLastError()!=0 {notice("Le champ de recherche n’a pas pu être initialisé.");return}
        let previous=if previous==0{None}else{Some(std::mem::transmute::<L,Proc>(previous))};
        SetLastError(0);
        let previous_list=SetWindowLongPtrW(list,-4,edit_proc as *const () as L);
        if previous_list==0 && GetLastError()!=0 {notice("La liste n’a pas pu être initialisée.");return}
        let previous_list=if previous_list==0{None}else{Some(std::mem::transmute::<L,Proc>(previous_list))};
        S.with(|s|s.replace(Some(State{hwnd,ed,list,status,premiere:N,previous,previous_list,folder,epoch:String::new(),entries:vec![],shown:vec![],bg,field,accent})));
        let enabled:i32=1;
        DwmSetWindowAttribute(hwnd,20,(&enabled as *const i32).cast(),4);
        // Register Alt+Space only while Premiere is foreground.
        let event_hook=SetWinEventHook(EVENT_SYSTEM_FOREGROUND,EVENT_SYSTEM_FOREGROUND,N,Some(foreground_event),0,0,0);
        if event_hook.is_null(){notice("Impossible de surveiller la fenetre active. Aucun raccourci global active.");return}
        sync_hotkey(hwnd);
        let mut msg:Msg=std::mem::zeroed();
        while GetMessageW(&mut msg,N,0,0)>0{TranslateMessage(&msg);DispatchMessageW(&msg);}
        UnhookWinEvent(event_hook);UnregisterHotKey(hwnd,1);DeleteObject(field);DeleteObject(accent);
    }
}
#[cfg(target_os="windows")]
fn main(){unsafe{win::run()}}
