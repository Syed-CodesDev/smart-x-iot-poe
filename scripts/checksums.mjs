// Reproducible archive integrity manifest; exclude generated caches and the manifest itself.
import { readdir, readFile, writeFile, rename } from 'node:fs/promises';
import { createHash } from 'node:crypto';
import { resolve, relative, join } from 'node:path';
const root=resolve(import.meta.dirname,'..');
const output='docs/evidence/SHA256SUMS.json';
const excluded=new Set(['.git','.vs','node_modules','bin','obj','dist','Data','TestResults']);
async function walk(dir){
 const files=[];
 for(const item of await readdir(dir,{withFileTypes:true})){
  if(excluded.has(item.name))continue;
  const p=join(dir,item.name);
  if(item.isDirectory())files.push(...await walk(p));
  else if(item.isFile()&&!p.endsWith('.tmp'))files.push(p);
 }
 return files;
}
const sums={};
for(const path of (await walk(root)).sort()){
 const name=relative(root,path).replaceAll('\\','/');
 if(name===output)continue;
 sums[name]=createHash('sha256').update(await readFile(path)).digest('hex');
}
if(process.argv.includes('--verify')){
 const expected=JSON.parse(await readFile(join(root,output),'utf8'));
 const names=new Set([...Object.keys(expected),...Object.keys(sums)]);
 const errors=[...names].filter(p=>expected[p]!==sums[p]);
 if(errors.length){console.error('Checksum mismatch:',errors.join('\n'));process.exitCode=1;}
 else console.log(`Verified ${names.size} files.`);
}else{
 const temp=join(root,output+'.tmp');await writeFile(temp,JSON.stringify(sums,null,2)+'\n');await rename(temp,join(root,output));console.log(`Wrote ${Object.keys(sums).length} checksums.`);
}
