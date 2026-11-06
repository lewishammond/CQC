using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace CQC.Game.Simulation.Analysis
{
    /// <summary>Writes the human/Claude-facing outputs: flags.md (plain text) and report.html (self-contained, no
    /// external scripts). The caller serialises the summary to JSON and writes the files.</summary>
    public static class SimReportWriter
    {
        /// <summary>One run as listed in the reports.</summary>
        public readonly struct RunEntry
        {
            public readonly string Folder;
            public readonly SimRun Run;
            public readonly SimRunMetrics Metrics;

            public RunEntry(string folder, SimRun run, SimRunMetrics metrics)
            {
                Folder = folder;
                Run = run;
                Metrics = metrics;
            }
        }

        public static string FlagsMarkdown(SimBatchSummary summary, IReadOnlyList<RunEntry> runs)
        {
            var sb = new StringBuilder();
            sb.Append("# Red flags: ").Append(summary.Batch).Append('\n');
            sb.Append("Created ").Append(summary.CreatedUtc).Append(" UTC. Severity: Bug = probably broken, Warning = probably a design/tuning problem, Info = worth a look.\n");
            sb.Append("Evidence: each run folder has run.json (everything), events.ndjson and samples.csv (t, pilot, x, y, ...). ");
            sb.Append("ActionChanged events show what each bot's brains decided.\n\n");

            foreach (var variant in summary.Variants)
            {
                sb.Append("## ").Append(variant.Name).Append(" (").Append(variant.Map).Append(", ").Append(variant.Mode)
                    .Append(", ").Append(variant.Runs).Append(" runs");
                if (variant.FailedRuns > 0)
                    sb.Append(", ").Append(variant.FailedRuns).Append(" failed");
                sb.Append(")\n\n");
                if (variant.Flags.Count == 0)
                {
                    sb.Append("No red flags.\n\n");
                    continue;
                }
                foreach (var count in variant.Flags)
                    sb.Append("- **").Append(count.Severity).Append("** `").Append(count.Code).Append("` in ")
                        .Append(count.Runs).Append('/').Append(variant.Runs).Append(" runs. e.g. ").Append(count.Example)
                        .Append('\n');
                sb.Append('\n');

                foreach (var entry in runs)
                {
                    if (entry.Run.Info.VariantIndex != variant.Index || entry.Metrics.Flags.Count == 0)
                        continue;
                    sb.Append("### ").Append(entry.Folder).Append(" (seed ").Append(entry.Run.Info.Seed).Append(", ")
                        .Append(entry.Run.Info.EndReason).Append(", ").Append(F(entry.Run.Info.Duration)).Append("s)\n");
                    foreach (var flag in entry.Metrics.Flags)
                    {
                        sb.Append("- [").Append(flag.Severity).Append("] `").Append(flag.Code).Append('`');
                        if (flag.Pilot >= 0)
                            sb.Append(" pilot ").Append(flag.Pilot).Append(" (").Append(flag.PilotName).Append(')');
                        if (flag.To > 0f)
                            sb.Append(" t=").Append(F(flag.From)).Append("–").Append(F(flag.To)).Append('s');
                        sb.Append(": ").Append(flag.Message).Append('\n');
                    }
                    sb.Append('\n');
                }
            }
            return sb.ToString();
        }

        public static string Html(SimBatchSummary summary, string summaryJson)
        {
            var catalog = new StringBuilder("[");
            for (int i = 0; i < SimMetricCatalog.All.Count; i++)
            {
                var info = SimMetricCatalog.All[i];
                if (i > 0)
                    catalog.Append(',');
                catalog.Append("{\"key\":").Append(Q(info.Key)).Append(",\"group\":").Append(Q(info.Group))
                    .Append(",\"label\":").Append(Q(info.Label)).Append(",\"meaning\":").Append(Q(info.Meaning))
                    .Append(",\"format\":").Append(Q(info.Format.ToString()))
                    .Append(",\"min\":").Append(F(info.HealthyMin))
                    .Append(",\"max\":").Append(info.HealthyMax >= float.MaxValue ? "null" : F(info.HealthyMax)).Append('}');
            }
            catalog.Append(']');

            return Template
                .Replace("/*TITLE*/", Escape(summary.Batch))
                .Replace("/*SUMMARY*/", summaryJson.Replace("</", "<\\/"))
                .Replace("/*CATALOG*/", catalog.ToString().Replace("</", "<\\/"));
        }

        private static string F(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

        private static string Q(string text)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in text ?? string.Empty)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': break;
                    default:
                        if (c < ' ')
                            sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else
                            sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }

        private static string Escape(string text) =>
            (text ?? string.Empty).Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

        // Colours are Superficial35 swatches: Ink background, Plum panels, Ice text, Mist muted, Green/Gold/Red states,
        // heatmap ramp Ink → Indigo → Ocean → Cyan → Mint → Yellow → Gold.
        private const string Template = @"<!doctype html>
<html><head><meta charset=""utf-8""><title>Sim report: /*TITLE*/</title>
<style>
body{background:#1B1A2B;color:#C7E0E3;font:14px/1.45 system-ui,Segoe UI,sans-serif;margin:24px;max-width:1400px}
h1,h2,h3{color:#FFFFFF;font-weight:600} h2{margin-top:36px;border-bottom:1px solid #323266;padding-bottom:4px}
.muted{color:#9FB2B5} .panel{background:#312836;border-radius:6px;padding:12px 16px;margin:12px 0}
table{border-collapse:collapse;margin:8px 0;width:100%} th,td{padding:5px 8px;text-align:left;border-bottom:1px solid #323266;vertical-align:top}
th{color:#9FB2B5;font-weight:600} td.num{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}
.ok{color:#7AC259} .warn{color:#FFBC57} .bug{color:#BD4844} .info{color:#4FA7B8}
.tag{display:inline-block;border-radius:3px;padding:0 6px;font-size:12px;font-weight:600;color:#09090F}
.tag.Bug{background:#BD4844} .tag.Warning{background:#FFBC57} .tag.Info{background:#4FA7B8}
.maps{display:flex;gap:16px;flex-wrap:wrap} .maps figure{margin:0} canvas{background:#09090F;border-radius:4px}
figcaption{color:#9FB2B5;font-size:12px;text-align:center}
</style></head><body>
<h1>Sim report: /*TITLE*/</h1>
<div class=""panel muted"">Bots play like bots: trust <b>differences</b> (variant vs baseline, map vs map) more than absolute numbers.
Green = inside the rough healthy band, gold = outside it. ""Likely real"" = the change is bigger than twice its noise; with few runs, run more before deciding.</div>
<div id=""out""></div>
<script>
const S=/*SUMMARY*/;
const C=/*CATALOG*/;
const out=document.getElementById('out');
const el=(t,a={},...k)=>{const e=document.createElement(t);for(const[n,v]of Object.entries(a))n==='class'?e.className=v:e.setAttribute(n,v);for(const c of k)e.append(c);return e;};
const fmt=(f,v)=>v==null||isNaN(v)?'–':f==='Percent'?(v*100).toFixed(0)+'%':f==='Seconds'?v.toFixed(1)+'s':(Math.abs(v)>=10?v.toFixed(1):v.toFixed(2));
const fmtDiff=(f,v)=>(v>0?'+':'')+(f==='Percent'?(v*100).toFixed(0)+' pts':fmt(f,v));
const cat=k=>C.find(c=>c.key===k);
const healthy=(c,v)=>v>=c.min&&(c.max==null||v<=c.max);
const V=S.Variants;
out.append(el('p',{class:'muted'},`Created ${S.CreatedUtc} UTC · ${V.length} variant(s) · ${V.reduce((a,v)=>a+v.Runs,0)} runs`));

// Red flags first: they are what to fix.
out.append(el('h2',{},'Red flags'));
for(const v of V){
  const p=el('div',{class:'panel'},el('h3',{},`${v.Name} `,el('span',{class:'muted'},`${v.Map} · ${v.Mode} · ${v.Runs} runs${v.FailedRuns?` · ${v.FailedRuns} failed`:''}`)));
  if(!v.Flags.length)p.append(el('div',{class:'ok'},'No red flags.'));
  else{const t=el('table',{},el('tr',{},el('th',{},'Severity'),el('th',{},'What'),el('th',{},'Runs'),el('th',{},'Example')));
    for(const f of v.Flags)t.append(el('tr',{},el('td',{},el('span',{class:'tag '+['Info','Warning','Bug'][f.Severity]},['Info','Warning','Bug'][f.Severity])),el('td',{},f.Code),el('td',{class:'num'},`${f.Runs}/${v.Runs}`),el('td',{},f.Example)));
    p.append(t);}
  out.append(p);
}

// Metrics by group, each variant side by side, with the change vs the baseline.
const groups=[...new Set(C.map(c=>c.group))];
for(const g of groups){
  const keys=C.filter(c=>c.group===g&&V.some(v=>v.Metrics.some(m=>m.Key===c.key)));
  if(!keys.length)continue;
  out.append(el('h2',{},g));
  const head=el('tr',{},el('th',{},'Metric'));
  V.forEach((v,i)=>{head.append(el('th',{class:'num'},v.Name));if(i>0)head.append(el('th',{class:'num'},'vs '+V[0].Name));});
  head.append(el('th',{},'How to read it'));
  const t=el('table',{},head);
  for(const c of keys){
    const r=el('tr',{},el('td',{},c.label));
    V.forEach((v,i)=>{
      const m=v.Metrics.find(m=>m.Key===c.key);
      const td=el('td',{class:'num'});
      if(m){td.append(el('span',{class:healthy(c,m.Mean)?'ok':'warn'},fmt(c.format,m.Mean)));if(m.Count>1)td.append(el('span',{class:'muted'},' ±'+fmt(c.format,m.Ci95).replace('s','')));}
      else td.append('–');
      r.append(td);
      if(i>0){const cmp=S.Comparisons.find(x=>x.Variant===v.Name&&x.Key===c.key);
        r.append(el('td',{class:'num '+(cmp&&cmp.Likely?'info':'muted')},cmp?fmtDiff(c.format,cmp.Diff)+(cmp.Likely?' (likely real)':''):'–'));}
    });
    r.append(el('td',{class:'muted'},c.meaning+(c.max!=null||c.min>0?` Healthy ≈ ${fmt(c.format,c.min)}${c.max!=null?'–'+fmt(c.format,c.max):'+'}.`:'')));
    t.append(r);
  }
  out.append(t);
}

// Win rates: near 50% (1 ÷ players in free-for-all) within a group means fair.
out.append(el('h2',{},'Win rates'));
out.append(el('p',{class:'muted'},'Share of matches won. Free-for-all expects about 1 ÷ number of pilots; teams expect 50%. The range is the 95% interval: overlapping ranges are not a real difference yet.'));
for(const v of V){
  if(!v.WinRates.length)continue;
  const t=el('table',{},el('tr',{},el('th',{},v.Name+': group'),el('th',{},'Who'),el('th',{class:'num'},'Wins'),el('th',{class:'num'},'Rate'),el('th',{class:'num'},'95% range')));
  for(const w of v.WinRates)t.append(el('tr',{},el('td',{},w.Group),el('td',{},w.Key),el('td',{class:'num'},`${w.Wins}/${w.Games}`),el('td',{class:'num'},(w.Rate*100).toFixed(0)+'%'),el('td',{class:'num muted'},`${(w.Low*100).toFixed(0)}–${(w.High*100).toFixed(0)}%`)));
  out.append(t);
  if(v.Matchups.length){
    const m=el('table',{},el('tr',{},el('th',{},'Ship A'),el('th',{},'Ship B'),el('th',{class:'num'},'A finished above B')));
    for(const x of v.Matchups)m.append(el('tr',{},el('td',{},x.ShipA),el('td',{},x.ShipB),el('td',{class:'num'},`${x.AWins}/${x.Games} (${(x.Rate*100).toFixed(0)}%)`)));
    out.append(m);
  }
}

// Heatmaps: where ships flew, fought and died, summed over all runs of a variant.
out.append(el('h2',{},'Heatmaps'));
out.append(el('p',{class:'muted'},'Top of the image is +Y. The circle is the arena edge. Brighter = more. Dark cells inside the circle = space nobody uses.'));
const ramp=['#1B1A2B','#323266','#296080','#4FA7B8','#83DBCE','#F7ED7B','#FFBC57'];
const hex=h=>[1,3,5].map(i=>parseInt(h.substr(i,2),16));
const rampAt=t=>{t=Math.max(0,Math.min(1,t))*(ramp.length-1);const i=Math.floor(t),f=t-i,a=hex(ramp[i]),b=hex(ramp[Math.min(i+1,ramp.length-1)]);return a.map((x,j)=>Math.round(x+(b[j]-x)*f));};
function heat(grid,n,title){
  const px=240,c=el('canvas',{width:px,height:px}),g=c.getContext('2d'),cell=px/n;
  const max=Math.max(1,...grid.map(x=>Math.sqrt(x)));
  for(let i=0;i<grid.length;i++){const x=i%n,y=Math.floor(i/n),[r,gg,b]=rampAt(Math.sqrt(grid[i])/max);g.fillStyle=`rgb(${r},${gg},${b})`;g.fillRect(x*cell,px-(y+1)*cell,cell+0.5,cell+0.5);}
  g.strokeStyle='#9FB2B5';g.beginPath();g.arc(px/2,px/2,px/2-1,0,Math.PI*2);g.stroke();
  return el('figure',{},c,el('figcaption',{},title));
}
for(const v of V){
  if(!v.Occupancy||!v.Occupancy.length)continue;
  out.append(el('h3',{},v.Name));
  out.append(el('div',{class:'maps'},heat(v.Occupancy,v.HeatmapCells,'Where ships flew'),heat(v.Fights,v.HeatmapCells,'Where ships fought'),heat(v.Deaths,v.HeatmapCells,'Where ships died')));
}
</script></body></html>";
    }
}
