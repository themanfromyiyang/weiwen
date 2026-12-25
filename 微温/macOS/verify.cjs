// Check all Mach-O slices and their signed pages in a packaged build.
const fs=require("fs"), path=require("path"), assert=require("assert"), crypto=require("crypto");
const root=process.argv[2], name="THERMIND";
assert(root && ["arm64","x64"].includes(process.argv[3]), "Usage: node verify.cjs THERMIND.app/Contents arm64|x64");
const cpu=process.argv[3]==="arm64"?0x100000c:0x1000007;
const plist=fs.readFileSync(path.join(root,"Info.plist"),"utf8");
for(const key of ["CFBundleName","CFBundleDisplayName","CFBundleExecutable"])
 assert(plist.includes(`<key>${key}</key><string>${name}</string>`), key);
assert(plist.includes(`<key>CFBundleIconFile</key><string>${name}.icns</string>`));
assert(fs.statSync(path.join(root,"Resources",name+".icns")).isFile());
assert(fs.statSync(path.join(root,"MacOS",name)).isFile());
const digest=data=>crypto.createHash("sha256").update(data).digest();
function validate(data,main){
 const be=p=>data.readUInt32BE(p), le=p=>data.readUInt32LE(p);
 if(be(0)===0xcafebabe){
  let cpus=[];
  for(let i=0;i<be(4);i++){
   const p=8+i*20, start=be(p+8);
   cpus.push(validate(data.subarray(start,start+be(p+12)),false));
  }
  assert(cpus.includes(cpu));return cpu;
 }
 assert.equal(le(0),0xfeedfacf);
 let offset=32,sig=0;
 for(let i=0;i<le(16);i++){if(le(offset)===29)sig=le(offset+8);offset+=le(offset+4)}
 assert(sig>0);assert.equal(be(sig),0xfade0cc0);
 const cd=sig+be(sig+16);
 assert.equal(be(cd),0xfade0c02);
 const start=cd+be(cd+16), limit=be(cd+32),step=2**data[cd+39],slots=be(cd+28);
 assert.equal(limit,sig);const width=data[cd+36],type=data[cd+37];assert(type===1||type===2);const hash=x=>crypto.createHash(type===1?"sha1":"sha256").update(x).digest();assert.equal(slots,Math.ceil(limit/step));
 for(let i=0;i<slots;i++)assert(hash(data.subarray(i*step,Math.min(limit,(i+1)*step))).equals(data.subarray(start+i*width,start+(i+1)*width)));
 if(main){assert.equal(type,2);
  for(let [index,name] of [[1,"Info.plist"],[3,"_CodeSignature/CodeResources"]])
   assert(digest(fs.readFileSync(path.join(root,name))).equals(data.subarray(start-index*32,start-index*32+32)));
  assert(data.includes(Buffer.from(name+".dll")));
 }
 return le(4);
}
for(let f of fs.readdirSync(path.join(root,"MacOS"))){
 let arch=validate(fs.readFileSync(path.join(root,"MacOS",f)),f===name);
 assert.equal(arch,cpu);console.log("OK",f);
}
