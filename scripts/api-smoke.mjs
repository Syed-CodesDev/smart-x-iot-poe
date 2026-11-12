// End-to-end HTTP checks against a running gateway. Node.js 22+; no test dependencies.
import assert from 'node:assert/strict';
import { writeFile } from 'node:fs/promises';
const base=process.env.API_URL??'http://localhost:5080';
async function call(path,method='GET',body,status=200){
 const r=await fetch(base+path,{method,headers:body?{'Content-Type':'application/json'}:undefined,body:body?JSON.stringify(body):undefined});
 const raw=await r.text();assert.equal(r.status,status,`${method} ${path}: ${raw}`);
 try{return JSON.parse(raw);}catch{return raw;}
}
const findings=[];const check=(name)=>findings.push({name,result:'PASS'});
assert.equal((await call('/api/pillars')).filter(p=>p.active).length,3);check('All three pillars active');
await call('/api/mesh/seed','POST',{nodes:100,readingsPerNode:250});
let graph=await call('/api/mesh/?source=02:00:00:00:00:02');
assert.equal(graph.nodes.length,101);assert.equal(graph.historyEntries,25000);assert.equal(graph.forest.edges.length,100);assert.equal(graph.forest.components,1);assert(graph.route.reachable);check('100-node graph, 25000 histories, connected MST');
const before=graph.route.path;const relay=before[1];assert.notEqual(relay,graph.gateway);
await call(`/api/mesh/nodes/${relay}/status`,'POST',{online:false});
graph=await call('/api/mesh/?source=02:00:00:00:00:02');assert(graph.route.reachable);assert(!graph.route.path.includes(relay));check('Failed relay excluded; alternate route remains');
await call(`/api/mesh/nodes/${relay}/status`,'POST',{online:true});
assert.deepEqual((await call('/api/mesh/?source=02:00:00:00:00:02')).route.path,before);check('Restoration recovers original least-cost route');
await call('/api/mesh/seed','POST',{nodes:2000,readingsPerNode:100});
graph=await call('/api/mesh/?source=02:00:00:00:07:D0');assert.equal(graph.nodes.length,2001);assert.equal(graph.forest.edges.length,2000);assert(graph.route.reachable);check('2000-sensor load and routing');
const mac='TEST-HISTORY';await call('/api/sensors','POST',{deviceMacAddress:mac,deploymentLocation:'Pretoria test greenhouse',category:'Environmental'},201);
assert((await call('/api/mesh/')).traversal.unreachable.includes(mac));
await call('/api/mesh/links','PUT',{from:mac,to:graph.gateway,cost:0.5});assert((await call('/api/mesh/?source='+mac)).route.reachable);check('Part 1 sensor automatically visible; link makes it reachable');
assert((await call('/api/mesh/')).criticalRelays.includes(graph.gateway));check('DFS single-point-of-failure analysis flags the gateway that is the only link to a leaf sensor');
await call('/api/telemetry/queue/pause','POST');
const packet={deviceMacAddress:mac,deploymentLocation:'Test greenhouse',category:'Environmental',metricName:'SoilMoisture',unit:'%',valueType:'Float',floatValue:55,timestampUtc:'2026-11-11T12:00:00Z'};
for(let i=0;i<205;i++)await call('/api/telemetry','POST',packet);
const qs=new URLSearchParams({mac,from:'2026-11-11T12:00:00Z',to:'2026-11-11T12:00:00Z',take:'100'});
assert.equal((await call('/api/mesh/history?'+qs)).items.length,0);
for(let i=0;i<205;i++)await call('/api/telemetry/queue/process-next','POST');
let page=await call('/api/mesh/history?'+qs);assert.equal(page.items.length,100);assert.equal(typeof page.nextTicks,'string');assert(page.hasMore);
const ids=new Set(page.items.map(r=>r.sequence));
while(page.hasMore){qs.set('afterTicks',page.nextTicks);qs.set('afterSequence',page.nextSequence);page=await call('/api/mesh/history?'+qs);for(const row of page.items){assert(!ids.has(row.sequence));ids.add(row.sequence);}}
assert.equal(ids.size,205);check('Live FIFO integrates with AVL; duplicate timestamp cursor pages preserve all 205 records');
await call('/api/telemetry','POST',{...packet,floatValue:null},400);await call('/api/mesh/history?mac=A&from=2026-11-12T00:00:00Z&to=2026-11-11T00:00:00Z','GET',undefined,400);

await call('/api/mesh/links','PUT',{from:mac,to:mac,cost:1},400);
await call('/api/mesh/seed','POST',{nodes:2000,readingsPerNode:2000},400);
await call('/api/mesh/?source=UNKNOWN','GET',undefined,404);check('Invalid values, ranges, links, oversized seed and unknown source rejected');
await call('/api/nodes/disconnected/'+mac,'POST');assert((await call('/api/mesh/')).traversal.down.includes(mac));
await call('/api/nodes/reconnect/'+mac,'POST');assert((await call('/api/mesh/?source='+mac)).route.reachable);check('Part 2 outage/reconnect reflected in Part 3');
await call('/api/commands/override','POST',{deviceMacAddress:mac,type:'TogglePump'},201);
assert((await call('/api/commands/undo','POST')).success);check('Part 2 override and undo still work');
await call(`/api/mesh/nodes/${graph.gateway}/status`,'POST',{online:false});
let down=await call('/api/mesh/');assert(down.traversal.down.includes(graph.gateway));assert.equal(down.traversal.connected.length,0);
assert(!(await call('/api/devices')).some(d=>d.macAddress===graph.gateway));
await call(`/api/mesh/nodes/${graph.gateway}/status`,'POST',{online:true});assert(!(await call('/api/mesh/')).traversal.down.includes(graph.gateway));
check('Gateway failure blocks delivery without adding a phantom device; restore recovers');
await call('/api/telemetry/queue/resume','POST');
const output={runAt:new Date().toISOString(),node:process.version,api:base,checks:findings,largeGraph:{nodes:graph.nodes.length,links:graph.edges.length,mstCost:graph.forest.totalCost,computeMs:graph.elapsedMs},note:'Seed is additive; clean restart required before reproducing exact totals.'};
console.log(JSON.stringify(output,null,2));
if(process.env.SMOKE_OUTPUT) await writeFile(process.env.SMOKE_OUTPUT,JSON.stringify(output,null,2));
