#[derive(Debug,Clone)]
pub struct Entry {
    pub id: String,
    pub name: String,
    pub kind: String,
    pub aliases: String,
}
fn hex(c:u8)->Option<u8> { match c { b'0'..=b'9'=>Some(c-b'0'), b'a'..=b'f'=>Some(c-b'a'+10), b'A'..=b'F'=>Some(c-b'A'+10), _=>None } }
pub fn decode(s:&str)->Option<String>{
    let b=s.as_bytes();let mut out=Vec::with_capacity(b.len());let mut i=0;
    while i<b.len(){if b[i]==b'%' {if i+2>=b.len(){return None} out.push(hex(b[i+1])?*16+hex(b[i+2])?);i+=3;}else{out.push(b[i]);i+=1;}}
    String::from_utf8(out).ok()
}
pub fn encode(s:&str)->String{
    const H:&[u8;16]=b"0123456789ABCDEF";
    let mut out=String::new();
    for b in s.bytes() {if b.is_ascii_alphanumeric()|| b"-_.!~*'()".contains(&b){out.push(b as char)}else{out.push('%');out.push(H[(b>>4)as usize]as char);out.push(H[(b&15)as usize]as char);}}
    out
}
pub fn parse(data:&str)->Option<(String,Vec<Entry>)>{
    let mut all=data.lines();let mut head=all.next()?.split('\t');if head.next()? != "PV1" {return None}
    let epoch=head.next()?;
    if epoch.len()>40||epoch.is_empty()||!epoch.bytes().all(|c|c.is_ascii_alphanumeric()||c==b'-'){return None}
    head.next()?.parse::<u64>().ok()?;
    if head.next().is_some(){return None}
    let mut entries=Vec::new();
    let mut seen=std::collections::HashSet::new();
    for line in all.take(10_000) {
        let c:Vec<&str>=line.split('\t').collect();
        if c.len()!=4{continue}
        let (Some(id),Some(name),Some(kind),Some(aliases))=(decode(c[0]),decode(c[1]),decode(c[2]),decode(c[3])) else{continue};
        if name.trim().is_empty()||name.len()>512||id.len()>512||!["video","audio","preset"].contains(&kind.as_str())||!seen.insert(id.clone()){continue}
        if name.chars().any(|c|c.is_control())||id.chars().any(|c|c.is_control()){continue}
        entries.push(Entry{id,name,kind,aliases});
    }
    Some((epoch.to_owned(),entries))
}
fn normalized(s:&str)->String {
    s.to_lowercase().chars().map(|x|match x{
        'à'|'â'|'ä'|'á'|'ã'=>'a','ç'=>'c','é'|'è'|'ê'|'ë'=>'e','î'|'ï'|'í'=>'i','ô'|'ö'|'ó'|'õ'=>'o',
        'ù'|'û'|'ü'|'ú'=>'u','ÿ'|'ý'=>'y','ñ'=>'n',_=>x}).collect()
}
pub fn search(items:&[Entry], query:&str)->Vec<usize>{
    let q=normalized(query);
    let mut out:Vec<(usize,i32)>=items.iter().enumerate().filter_map(|(i,e)|{
        let n=normalized(&e.name);
        let all=normalized(&format!("{} {}",e.id,e.aliases));
        let mut rank=if e.kind=="preset"{3}else{0};
        for token in q.split_whitespace(){
            rank+=if n==token {100} else if n.starts_with(token){65} else if n.contains(token){40} else if all.contains(token){22} else{return None};
        }
        Some((i,rank))
    }).collect();
    out.sort_by(|(a,sa),(b,sb)|sb.cmp(sa).then_with(||items[*a].name.cmp(&items[*b].name)));
    out.into_iter().take(12).map(|(i,_)|i).collect()
}
#[cfg(test)]
mod tests{
    use super::*;
    #[test] fn encoding(){ for item in ["flou gaussien","v:BAV Temporal Grid","é🌿","%\t\n"]{assert_eq!(decode(&encode(item)).unwrap(),item);} assert_eq!(decode("%ZZ"),None);}
    #[test] fn catalog(){let data="PV1\ta-b\t10\nv%3ABAV%20Temporal%20Grid\tGridvouille\tvideo\tTemporal%20Grid\np%3A1\tCl%C3%A9\tpreset\t\n";let (epoch,e)=parse(data).unwrap();assert_eq!(epoch,"a-b");assert_eq!(search(&e,"temporal grid"),[0]);assert_eq!(search(&e,"cle"),[1]);assert!(search(&e,"impossible").is_empty());assert!(parse("PV1\t../a\t10").is_none());}
}
