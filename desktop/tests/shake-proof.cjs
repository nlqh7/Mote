'use strict'
// Candidate desktop shake-gesture full-Follower proof. Pure Node on candidate engine; never opens windows or moves real cursor.
const fs = require('node:fs')
const path = require('node:path')
const assert = require('node:assert/strict')

const engDir = path.join(__dirname, '..', 'engine')
const read = n => fs.readFileSync(path.join(engDir, n + '.js'), 'utf8')
let followSrc = read('follow')
// Expose ShakeSense on Mote inside this test process only for black-box reference comparison.
if (/}\)\(\)\s*;?\s*$/.test(followSrc)) followSrc = followSrc.replace(/}\)\(\)\s*;?\s*$/, 'Mote.ShakeSense=ShakeSense;})()')
const Mote = Function([read('pose'), read('ink'), followSrc, read('softstep-data'), read('softstep')].join('\n') + '\nreturn Mote')()

const lines = []
function check(cond, msg) {
  lines.push((cond ? 'PASS: ' : 'FAIL: ') + msg)
  if (!cond) flush(1)
}
function flush(code) {
  fs.writeFileSync(path.join(require('node:os').tmpdir(), 'mote-shake-proof.txt'), lines.join('\n') + '\n', 'utf8')
  console.log(lines.slice(-3).join('\n'))
  process.exit(code)
}

// Full Follower pipeline simulation identical to render.cjs: integer physical px, dpi, u=40/size, cat initial offset +19.
function sim(cfg, fn, opts = {}) {
  const cssSize = cfg.cssSize || 64, dpi = cfg.dpi || 1.5, hz = cfg.hz || 120
  const size = Math.round(cssSize * dpi), u = 40 / size, dt = 1 / hz
  const cat = new Mote.Follower(19, 0, 0)
  cat.unitCss = cssSize / 40
  if (opts.before) opts.before(cat)
  const episodes = []
  let openEp = null
  const seconds = cfg.seconds || 3
  for (let i = 1; i <= Math.round(seconds * hz); i++) {
    const t = i * dt
    const p = fn(t)
    const xPhys = Math.round(p[0] * dpi), yPhys = Math.round(p[1] * dpi)
    cat.aim(xPhys * u, yPhys * u)
    if (opts.frameHook) opts.frameHook(cat, t)
    cat.update(dt)
    const k = cat.action ? cat.action.kind : cat.kind
    const isShake = k === 'spinFall' || k === 'purr360'
    if (isShake) {
      if (openEp && openEp.kind === k) openEp.end = t
      else { if (openEp) episodes.push(openEp); openEp = { kind: k, start: t, end: t } }
    } else if (openEp) { episodes.push(openEp); openEp = null }
  }
  if (openEp) episodes.push(openEp)
  // Mark episodes that were still running at simulation end.
  for (const e of episodes) e.ranToEnd = (Math.abs(e.end - seconds) < 1.5 / hz)
  return episodes
}

function human(amp, hz, tiltY = 0.2) {
  return t => {
    const ampJ = 1 + 0.14 * Math.sin(t * 37.3) + 0.08 * Math.sin(t * 61.7)
    const phase = 2 * Math.PI * (hz * t + 0.4 / 11.1 * (1 - Math.cos(11.1 * t))) + 0.3 * Math.sin(t * 17.0)
    return [amp * ampJ * Math.sin(phase), amp * tiltY * Math.sin(phase + 0.5)]
  }
}
const sine = (amp, hz) => t => [amp * Math.sin(2 * Math.PI * hz * t), 0]

try {
  // 1. Size invariance across 40/64/96 CSS px on full Follower pipeline.
  let mismatch = 0, total = 0
  for (const amp of [25, 40, 80, 120]) {
    for (const f of [3, 4.5, 5.5]) {
      const key = eps => eps.map(e => e.kind).join(',')
      const a = key(sim({ cssSize: 40, seconds: 1.5 }, human(amp, f)))
      const b = key(sim({ cssSize: 64, seconds: 1.5 }, human(amp, f)))
      const c = key(sim({ cssSize: 96, seconds: 1.5 }, human(amp, f)))
      total++; if (a !== b || b !== c) mismatch++
    }
  }
  check(mismatch === 0, 'size invariance 40/64/96 CSS px through full Follower (' + (total - mismatch) + '/' + total + ' match)')

  // 2. Gentle shake -> purr360 only.
  for (const [amp, f] of [[20, 2.5], [28, 3.5], [35, 3.5], [40, 3]]) {
    const eps = sim({ seconds: 1.5 }, human(amp, f))
    check(eps.length >= 1 && eps[0].kind === 'purr360' && !eps.some(e => e.kind === 'spinFall') && eps[0].start < 0.95,
      'gentle shake amp=' + amp + ' f=' + f + 'Hz -> purr360 only (got ' + JSON.stringify(eps.map(e => e.kind + '@' + (e.start * 1000 | 0))) + ')')
  }

  // 3. Hard shake -> spinFall that PLAYS FULL DURATION even while user keeps shaking!
  for (const [amp, f] of [[50, 6], [65, 4.5], [100, 5], [140, 5.5]]) {
    const eps = sim({ seconds: 4.6 }, human(amp, f))
    const sp = eps.find(e => e.kind === 'spinFall')
    check(sp && sp.start < 0.6 && (sp.end - sp.start) >= 3.3 && eps.filter(e => e.kind === 'spinFall').length === 1,
      'hard shake amp=' + amp + ' f=' + f + 'Hz while shaking nonstop -> one spinFall at ' + (sp ? (sp.start * 1000 | 0) : -1) + 'ms lasting ' + (sp ? (sp.end - sp.start).toFixed(2) : 0) + 's (no early cancel)')
  }

  // 4. Escalation: gentle purr360 starts, then user shakes hard -> upgrades to spinFall before purr360 natural end (2.6s).
  const esc = sim({ seconds: 4.2 }, t => t < 0.8 ? human(28, 3.5)(t) : [115 * Math.sin(2 * Math.PI * 5.5 * (t - 0.8)), 12 * Math.sin(2 * Math.PI * 5.5 * (t - 0.8))])
  const pEp = esc.find(e => e.kind === 'purr360'), sEp = esc.find(e => e.kind === 'spinFall')
  check(pEp && sEp && sEp.start > pEp.start && sEp.start < 1.8,
    'gentle purr360 escalates to spinFall when user shakes hard mid-turn (purr@' + (pEp ? (pEp.start * 1000 | 0) : -1) + 'ms, spin@' + (sEp ? (sEp.start * 1000 | 0) : -1) + 'ms)')

  // 5. Sleeping cat and clicking/pawing do not block shake; clicks cannot cut spinFall.
  const sleepHard = sim({ seconds: 7.5 }, t => t < 5 ? [0, 0] : human(110, 5)(t - 5))
  const spSleep = sleepHard.find(e => e.kind === 'spinFall')
  check(spSleep && spSleep.start < 5.7, 'cat asleep 5s then hard shake -> spinFall within 0.7s (got ' + (spSleep ? (spSleep.start).toFixed(2) + 's' : 'none') + ')')
  const clickShake = sim({ seconds: 4.8 }, human(105, 5), {
    frameHook: (cat, t) => {
      if (Math.abs(t - 0.05) < 0.004 || Math.abs(t - 0.2) < 0.004 || Math.abs(t - 1.1) < 0.004) cat.play('pawLeft')
    }
  })
  const spClick = clickShake.find(e => e.kind === 'spinFall')
  check(spClick && (spClick.end - spClick.start) >= 3.3, 'mouse clicks before & during spinFall do not block or cut it (duration=' + (spClick ? (spClick.end - spClick.start).toFixed(2) : 0) + 's)')

  // 6. False-positive resistance.
  let randSpin = 0
  for (const step of [5, 10, 18]) {
    let s0 = 9001 + step
    const rnd = () => { s0 = (s0 * 1664525 + 1013904223) >>> 0; return s0 / 4294967296 }
    let x = 0, y = 0
    const eps = sim({ seconds: 3 }, () => { x += (rnd() * 2 - 1) * step; y += (rnd() * 2 - 1) * step; return [x, y] })
    if (eps.some(e => e.kind === 'spinFall')) randSpin++
  }
  check(randSpin === 0, 'random jitter (5/10/18px steps over 3s) never triggers spinFall')
  const circ = sim({ seconds: 3 }, t => [55 * Math.cos(2 * Math.PI * 2.2 * t), 55 * Math.sin(2 * Math.PI * 2.2 * t)])
  check(circ.length === 0, 'circular pointer motion triggers neither spinFall nor purr360')
  // Bursts separated by long stillness (>400ms) -> segment dur > 600ms and >60ms gaps break chain (cross-checked vs original Shake).
  const pauses = sim({ seconds: 4.0 }, t => {
    const local = t % 0.75
    if (local > 0.22) return [0, 0] // 530ms complete stillness after partial motion
    return [70 * Math.sin(2 * Math.PI * 5.5 * local), 0]
  })
  check(pauses.length === 0, 'swings separated by >400ms stillness never accumulate into a shake (got ' + pauses.map(e => e.kind).join(',') + ')')
  const slowWide = sim({ seconds: 4 }, sine(180, 1.0))
  check(slowWide.length === 0, 'wide slow sweep (amp=180px at 1Hz) never triggers shake (' + slowWide.map(e => e.kind).join(',') + ')')
  const tele = sim({ seconds: 3 }, t => {
    const k = Math.floor(t / 0.12), f = (t % 0.12) / 0.12
    // Teleports of 400px after ~90ms idle: distinct jump positions.
    const pts = [[0, 0], [400, 0], [-200, 100], [500, -80], [100, 300]]
    const p = pts[k % pts.length]
    return f < 0.15 ? [p[0], p[1]] : [p[0], p[1]]
  })
  check(!tele.some(e => e.kind === 'spinFall'), 'teleport-like pointer jumps never trigger spinFall')
  // Freshness rule (original mA window <420ms since newest stroke end): stale completed strokes expire
  // from chain count n so quiet timer can re-arm cleanly after stopping.
  const sF = new Mote.ShakeSense()
  sF.point(0, 0, 0); sF.point(80, 0, 80); sF.point(0, 0, 160); sF.point(80, 0, 240); sF.point(0, 0, 320)
  const rFreshNow = sF.read(330)
  const rFreshLater = sF.read(240 + 430) // 430ms after newest completed stroke et=240 -> expired
  check(rFreshNow.n >= 3 && rFreshLater.n === 0, 'completed strokes expire from active chain after 420ms of no new stroke (n=' + rFreshNow.n + ' -> ' + rFreshLater.n + ')')
  // Brief fast burst that already qualifies triggers DURING the burst and finishes cleanly without chain loops.
  const burstStop = sim({ seconds: 4.6 }, t => t <= 0.28 ? [120 * Math.sin(2 * Math.PI * 14 * t), 0] : [0, 0])
  check(burstStop.length === 1 && burstStop[0].kind === 'spinFall' && burstStop[0].start < 0.3 && (burstStop[0].end - burstStop[0].start) >= 3.3, 'brief violent burst then full stop -> one full spinFall, never repeats after stopping')

  // 7. Re-arm after cooldown + rest pause.
  const twoRounds = sim({ seconds: 10.5 }, t => {
    if (t < 1.2) return [95 * Math.sin(2 * Math.PI * 5.5 * t), 0]
    if (t < 7.0) return [0, 0]
    return [95 * Math.sin(2 * Math.PI * 5.5 * (t - 7)), 0]
  })
  check(twoRounds.filter(e => e.kind === 'spinFall').length === 2, 'two well-separated hard shakes trigger two clean spinFalls (count=' + twoRounds.filter(e => e.kind === 'spinFall').length + ')')

  lines.push('ALL FULL-FOLLOWER SHAKE PROOFS PASSED (' + lines.length + ' checks).')
  flush(0)
} catch (e) {
  lines.push('EXCEPTION: ' + (e && e.stack || e))
  flush(2)
}
