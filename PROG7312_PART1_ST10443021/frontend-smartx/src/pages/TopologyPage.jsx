import { useCallback, useEffect, useMemo, useState } from "react";
import { Link } from "react-router-dom";
import { api } from "../api.js";
import { usePolling } from "../hooks/usePolling.js";
import "./topology.css";

const initialRange = { from: new Date(Date.now() - 86400000).toISOString().slice(0,16), to: new Date(Date.now() + 3600000).toISOString().slice(0,16), metric: "" };
const edgeKey = (a,b) => [a.toLowerCase(),b.toLowerCase()].sort().join("|");

// The SVG is a bounded view of the complete backend graph. Routing always uses
// every active vertex, even when only a display subset is rendered (Meta Platforms, 2026b).
function MeshView({ data, selected, onSelect, subnet }) {
    const view = useMemo(() => {
        const required = new Set([data.gateway, selected, ...(data.route?.path ?? [])]);
        const candidates = data.nodes.filter(n => !subnet || n.subnet === subnet);
        const nodes = [...data.nodes.filter(n => required.has(n.id)), ...candidates.filter(n => !required.has(n.id))].slice(0,180);
        const positions = new Map(nodes.map((n,i) => {
            if (n.id === data.gateway) return [n.id,{x:450,y:290}];
            const angle=i*2.399963, radius=65+210*Math.sqrt(i/Math.max(1,nodes.length));
            return [n.id,{x:450+Math.cos(angle)*radius*1.45,y:290+Math.sin(angle)*radius}];
        }));
        return {nodes, positions};
    }, [data,selected,subnet]);
    const mst = new Set(data.forest.edges.map(e => edgeKey(e.from,e.to)));
    const path = data.route?.path ?? [];
    const route = new Set(path.slice(1).map((id,i) => edgeKey(path[i],id)));
    const down = new Set(data.traversal.down.map(s=>s.toLowerCase()));
    const reachable = new Set(data.traversal.connected.map(s=>s.toLowerCase()));
    const critical = new Set((data.criticalRelays ?? []).map(s=>s.toLowerCase()));
    return <>
        <svg className="mesh-canvas" viewBox="0 0 900 580" role="group" aria-label="Mesh network: grey wireless links, blue spanning backbone, gold selected route, crossed red offline nodes">
            {data.edges.map(e => {
                const a=view.positions.get(e.from), b=view.positions.get(e.to); if(!a||!b) return null;
                const key=edgeKey(e.from,e.to), dead=down.has(e.from.toLowerCase())||down.has(e.to.toLowerCase());
                return <line key={key} x1={a.x} y1={a.y} x2={b.x} y2={b.y} className={dead?"mesh-dead":route.has(key)?"mesh-route":mst.has(key)?"mesh-mst":"mesh-edge"}><title>{e.from} ↔ {e.to}: {e.cost.toFixed(2)} cost units</title></line>;
            })}
            {view.nodes.map(n => {
                const p=view.positions.get(n.id), offline=down.has(n.id.toLowerCase());
                const label=n.isGateway?"GW":n.id.slice(-5);
                return <g key={n.id} transform={`translate(${p.x},${p.y})`} tabIndex="0" role="button" aria-label={`Select ${n.label}, ${n.id}${offline?", offline":""}`} onClick={()=>onSelect(n.id)} onKeyDown={e=>{if(e.key==="Enter"||e.key===" "){e.preventDefault();onSelect(n.id);}}}>
                    <title>{n.label} | {n.id} | {offline?"Offline":reachable.has(n.id.toLowerCase())?"Connected":"Isolated"}{critical.has(n.id.toLowerCase())?" | Single point of failure":""}</title>
                    <circle r={n.isGateway?24:15} className={`mesh-node ${offline?"down":!reachable.has(n.id.toLowerCase())?"isolated":""} ${critical.has(n.id.toLowerCase())?"critical":""} ${selected===n.id?"chosen":""}`} />
                    <text textAnchor="middle" dy="4">{offline?"×":label}</text>
                </g>;
            })}
        </svg>
        <p className="muted">Showing {view.nodes.length} of {data.nodes.length} nodes. Grey: candidate link · Blue: minimum spanning forest · Gold: selected least-cost route · Red ×: offline · Amber: isolated · Dashed ring: single point of failure. Select any MAC below, including nodes outside this view.</p>
    </>;
}

export default function TopologyPage() {
    const [data,setData]=useState(null), [selected,setSelected]=useState(""), [draft,setDraft]=useState(""), [gateway,setGateway]=useState("");
    const [notice,setNotice]=useState(""), [error,setError]=useState(""), [busy,setBusy]=useState(false);
    const [nodes,setNodes]=useState(100), [readings,setReadings]=useState(250), [subnet,setSubnet]=useState("");
    const [range,setRange]=useState(initialRange), [query,setQuery]=useState(null), [page,setPage]=useState(null), [historyBusy,setHistoryBusy]=useState(false);
    const [link,setLink]=useState({from:"",to:"",cost:1});
    const refresh=useCallback(async(signal)=>{
        const qs=new URLSearchParams(); if(selected) qs.set("source",selected); if(gateway) qs.set("gateway",gateway);
        try { const value=await api(`/api/mesh/?${qs}`,{signal}); if(!signal?.aborted){setData(value);setError("");} }
        catch(e){ if(!signal?.aborted) setError(e.message); }
    },[selected,gateway]);
    usePolling(refresh,3000);
    useEffect(()=>{
        if(!query) return undefined;
        const ctrl=new AbortController();
        api(`/api/mesh/history?${new URLSearchParams(query)}`,{signal:ctrl.signal}).then(v=>{
            if(!ctrl.signal.aborted){setPage(v);setHistoryBusy(false);}
        }).catch(e=>{if(!ctrl.signal.aborted){setError(e.message);setHistoryBusy(false);}});
        return ()=>ctrl.abort();
    },[query]);
    const act=async(fn)=>{
        setBusy(true); setError("");setNotice("");
        try { const r=await fn(); setNotice(r?.note??"Network updated. Routes and backbone have been recalculated.");await refresh(); }
        catch(e){setError(e.message);}finally{setBusy(false);}
    };
    const select=(id)=>{setSelected(id);setDraft(id);setPage(null);setQuery(null);setHistoryBusy(false);};
    // Only a complete, known identifier becomes the selection, so half-typed text never reaches the API.
    const typeMac=(text)=>{
        setDraft(text);
        const trimmed=text.trim();
        if(!trimmed){ if(selected){setSelected("");setPage(null);setQuery(null);setHistoryBusy(false);} return; }
        const match=data?.nodes.find(n=>n.id.toLowerCase()===trimmed.toLowerCase());
        if(match&&match.id!==selected){setSelected(match.id);setPage(null);setQuery(null);setHistoryBusy(false);}
    };
    const queryHistory=(event)=>{
        event.preventDefault();
        if(!selected){setError("Select a sensor MAC first.");return;}
        const from=new Date(range.from+":00Z"),to=new Date(range.to+":00Z");
        if(!Number.isFinite(from.getTime())||!Number.isFinite(to.getTime())||from>to){setError("Enter a valid UTC range with From before To.");return;}
        setPage(null);setHistoryBusy(true);setError("");
        setQuery({mac:selected,from:from.toISOString(),to:to.toISOString(),metric:range.metric,take:100});
    };
    const nextPage=()=>{setHistoryBusy(true);setQuery({...query,afterTicks:page.nextTicks,afterSequence:page.nextSequence});};
    const offline=data?.traversal.down.some(id=>id.toLowerCase()===selected.toLowerCase());
    return <main className="topology-page">
        <section className="mesh-heading"><div><p className="mesh-eyebrow">SMART-X / FINAL PoE / NETWORK OPERATIONS</p><h1>Network Topology &amp; Mesh Routing</h1><p className="muted">Trace ESP32 telemetry across hydroponics, utilities and the micro-grid. Fail a relay and watch the mesh find its next hop.</p></div><Link to="/command-stream">Open command stream →</Link></section>
        {error&&<div className="mesh-notice error" role="alert">{error}</div>}{notice&&<div className="mesh-notice" role="status">{notice}</div>}
        <section className="card mesh-controls"><h2>Seed the simulated network</h2><p className="muted">Additive seed preserves existing history. API restart clears simulated state. No physical hardware is required.</p>
            <div className="mesh-form-row"><label>ESP32 sensors<input type="number" min="4" max="2000" value={nodes} onChange={e=>setNodes(Number(e.target.value))}/></label><label>Readings per sensor<input type="number" min="1" max="2000" value={readings} onChange={e=>setReadings(Number(e.target.value))}/></label><button disabled={busy} onClick={()=>act(()=>api("/api/mesh/seed",{method:"POST",body:{nodes,readingsPerNode:readings}}))}>{busy?"Working…":"Seed mesh + history"}</button><button disabled={busy} onClick={()=>act(()=>api("/api/mesh/seed",{method:"POST",body:{nodes:2000,readingsPerNode:100}}))}>Load 2,000 sensors / 200,000 readings</button></div>
        </section>
        {data?<>
            <section className="mesh-stats" aria-label="Mesh statistics">{[["Nodes",data.nodes.length],["BFS reachable",data.traversal.connected.length],["Offline",data.traversal.down.length],["Isolated online",data.traversal.unreachable.length],["Components",data.forest.components],["Single points of failure",(data.criticalRelays??[]).length],["History records",data.historyEntries.toLocaleString()]].map(([label,value])=><div key={label}><strong>{value}</strong><span>{label}</span></div>)}</section>
            <div className="mesh-columns"><section className="card"><div className="mesh-form-row"><h2>Wireless mesh</h2><label>Display subnet<select value={subnet} onChange={e=>setSubnet(e.target.value)}><option value="">All subnets</option>{[...new Set(data.nodes.map(n=>n.subnet))].map(s=><option key={s}>{s}</option>)}</select></label></div><MeshView data={data} selected={selected} onSelect={select} subnet={subnet}/><p className="muted">Prim: {data.forest.edges.length} backbone edges · total {data.forest.totalCost.toFixed(2)} simulated energy units · computation {data.elapsedMs.toFixed(2)} ms. A forest with multiple components cannot deliver every sensor to this gateway.</p></section>
            <section className="card"><h2>Track a sensor</h2><label>MAC / unique identifier<input list="mesh-macs" value={draft} onChange={e=>typeMac(e.target.value)} placeholder="Select or paste a MAC"/>{draft.trim()&&!selected&&<span className="muted">Keep typing or pick a known identifier from the list.</span>}</label><datalist id="mesh-macs">{data.nodes.map(n=><option key={n.id} value={n.id}>{n.label}</option>)}</datalist>
                <label>Gateway / BFS traversal root<select value={gateway||data.gateway} onChange={e=>setGateway(e.target.value)}>{data.nodes.map(n=><option key={n.id} value={n.id}>{n.label} ({n.id})</option>)}</select></label>
                <button disabled={busy||!selected} onClick={()=>act(()=>api(`/api/mesh/nodes/${encodeURIComponent(selected)}/status`,{method:"POST",body:{online:!!offline}}))}>{offline?"Restore selected node":"Fail selected node"}</button>
                <h3>Least-cost packet route</h3>{data.route?<><p>{data.route.reachable?`${Math.max(0,data.route.path.length-1)} hops · ${data.route.cost.toFixed(2)} cost units`:data.route.message}</p><ol className="mesh-path">{data.route.path.map(id=><li key={id}>{id}</li>)}</ol></>:<p className="muted">Select a MAC to trace its next hops.</p>}
                <h3>Minimum spanning backbone route</h3><p>{data.backboneRoute?.reachable?`${data.backboneRoute.path.length-1} hops · ${data.backboneRoute.cost.toFixed(2)} units`:"No backbone route selected or available."}</p><p className="muted">The MST minimises total backbone cost. Dijkstra finds the cheapest individual packet route; these paths may differ. Weights are simulation inputs.</p>
                <h3>Single points of failure (DFS)</h3>
                {(data.criticalRelays??[]).length?<><p className="muted">Losing any of these online nodes would split part of the mesh from the rest. Add a second link around them.</p><ul className="mesh-critical">{data.criticalRelays.map(id=><li key={id}><button type="button" className="link-button" onClick={()=>select(id)}>{id}</button>{id.toLowerCase()===String(data.gateway).toLowerCase()&&<span className="muted"> (gateway: a sensor depends on it as its only link)</span>}</li>)}</ul></>:<p className="muted">None. Every online node has an alternate path, so one failure cannot partition the mesh.</p>}
                <details><summary>BFS device health and hop parents</summary><p>Offline: {data.traversal.down.join(", ")||"None"}</p><p>Online but unreachable: {data.traversal.unreachable.join(", ")||"None"}</p><div className="mesh-scroll"><table><thead><tr><th>Node</th><th>BFS parent toward root</th></tr></thead><tbody>{Object.entries(data.traversal.parents).map(([n,p])=><tr key={n}><td>{n}</td><td>{p}</td></tr>)}</tbody></table></div></details>
            </section></div>
            <section className="card"><h2>Timestamped telemetry history · AVL index</h2><p className="muted">Queries use the selected MAC. All times are UTC. Equal timestamps remain separate; pages return 100 readings. Only processed live telemetry appears here; paused FIFO packets appear after processing.</p>
                <form className="mesh-form-row" onSubmit={queryHistory}><label>From (UTC)<input type="datetime-local" required value={range.from} onChange={e=>setRange({...range,from:e.target.value})}/></label><label>To (UTC)<input type="datetime-local" required value={range.to} onChange={e=>setRange({...range,to:e.target.value})}/></label><label>Metric (optional)<input value={range.metric} placeholder="SoilMoisture" onChange={e=>setRange({...range,metric:e.target.value})}/></label><button disabled={!selected||historyBusy}>{historyBusy?"Querying…":"Query historical range"}</button></form>
                {page&&<><p>AVL height {page.treeHeight} · sensor records {page.sensorEntries.toLocaleString()} · visited {page.visitedNodes} nodes · {page.elapsedMs.toFixed(3)} ms</p><div className="mesh-scroll"><table><thead><tr><th>UTC timestamp</th><th>MAC</th><th>Metric</th><th>Value</th><th>Unit</th></tr></thead><tbody>{page.items.map(r=><tr key={r.sequence}><td>{r.timestampUtc}</td><td>{r.deviceMacAddress}</td><td>{r.metricName}</td><td>{r.valueDisplay}</td><td>{r.unit}</td></tr>)}</tbody></table></div>{!page.items.length&&<p>No readings in this range.</p>}{page.hasMore&&<button disabled={historyBusy} onClick={nextPage}>Next 100 readings →</button>}</>}
            </section>
            <section className="card"><h2>Manage candidate wireless links</h2><p className="muted">Register a sensor in <Link to="/ingestion">Ingestion</Link>, then link it here. Failure excludes incident links; restoration makes them eligible again. Live telemetry or reconnect from Part 2 also restores a node.</p>
                <form className="mesh-form-row" onSubmit={e=>{e.preventDefault();act(()=>api("/api/mesh/links",{method:"PUT",body:{...link,cost:Number(link.cost)}}));}}><label>From MAC<input required list="mesh-macs" value={link.from} onChange={e=>setLink({...link,from:e.target.value})}/></label><label>To MAC<input required list="mesh-macs" value={link.to} onChange={e=>setLink({...link,to:e.target.value})}/></label><label>Energy cost units<input required type="number" min="0.01" max="1000000" step="0.01" value={link.cost} onChange={e=>setLink({...link,cost:e.target.value})}/></label><button disabled={busy}>Add / update link</button><button type="button" disabled={busy||!link.from||!link.to} onClick={()=>act(()=>api(`/api/mesh/links?${new URLSearchParams({from:link.from,to:link.to})}`,{method:"DELETE"}))}>Remove link</button></form>
            </section>
        </>:<p role="status">Loading topology…</p>}
    </main>;
}
