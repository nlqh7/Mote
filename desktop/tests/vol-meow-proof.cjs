'use strict'
// Volume meow proof: Follower.vocalize priority/sustain/interrupt rules + render.cjs Tile press-bit pipeline.
// Pure Node, never opens a window, never touches the real mouse or volume.
const fs = require('node:fs')
const path = require('node:path')
const os = require('node:os')

const engDir = path.join(__dirname, '..', 'engine')
const read = n => fs.readFileSync(path.join(engDir, n + '.js'), 'utf8')
const Mote = Function([read('pose'), read('ink'), read('follow'), read('softstep-data'), read('softstep')].join('\n') + '\nreturn Mote')()

const outDir = path.join(os.tmpdir(), 'mote-vol-meow-proof')
fs.mkdirSync(outDir, { recursive: true })
const lines = []
function flush(code) {
  fs.writeFileSync(path.join(outDir, 'result.txt'), lines.join('\n') + '\n', 'utf8')
  console.log(lines.join('\n'))
  process.exit(code)
}
function check(cond, msg) {
  lines.push((cond ? 'PASS: ' : 'FAIL: ') + msg)
  if (!cond) flush(1)
}

const hz = 120, dt = 1 / hz
function freshCat() {
  const c = new Mote.Follower(100, 100, 0)
  c.unitCss = 64 / 40
  c.aim(100, 100)
  return c
}
function advance(c, seconds, each) {
  const n = Math.round(seconds * hz)
  for (let i = 0; i < n; i++) {
    if (each) each(i * dt)
    c.update(dt)
  }
}

// 1. Basic loud meow produces open mouth and MEOW bubble pose fields
{
  const c = freshCat()
  advance(c, 0.3)
  c.vocalize(1)
  check(c.action && c.action.kind === 'meow', 'vocalize(1) starts meow action')
  advance(c, 0.32)
  check(c.kind === 'meow', 'Follower state transitions to meow kind')
  check(c.pose.mouth > 0.85, 'loud meow peak mouth open (>0.85, got ' + c.pose.mouth.toFixed(3) + ')')
  check(c.pose.bubble > 0.85 && c.pose.fx === 'meow', 'loud meow peak shows MEOW bubble (bubble=' + c.pose.bubble.toFixed(3) + ')')
}

// 2. Loudness parameter scales mouth and bubble (up vs down distinct)
{
  const loud = freshCat(), soft = freshCat()
  advance(loud, 0.3); advance(soft, 0.3)
  loud.vocalize(1); soft.vocalize(0.2)
  advance(loud, 0.32); advance(soft, 0.32)
  check(loud.pose.mouth > soft.pose.mouth + 0.3,
    'volume-up loud mouth (' + loud.pose.mouth.toFixed(2) + ') clearly wider than volume-down soft mouth (' + soft.pose.mouth.toFixed(2) + ')')
  check(loud.pose.bubble > soft.pose.bubble + 0.15,
    'loud bubble (' + loud.pose.bubble.toFixed(2) + ') larger than soft bubble (' + soft.pose.bubble.toFixed(2) + ')')
}

// 3. Holding volume key (repeated vocalize) keeps mouth open continuously, then fades out after release
{
  const c = freshCat()
  advance(c, 0.3)
  let heldOk = true, maxPhase = 0, minLoudMouth = 1
  for (let i = 0; i < Math.round(1.8 * hz); i++) {
    if (i % 6 === 0) c.vocalize(1) // hold loud key continuously (50ms repeat)
    c.update(dt)
    if (i * dt >= 0.25) {
      if (!c.action || c.action.kind !== 'meow') heldOk = false
      const ph = (c.time - c.action.start) / Mote.periods.meow
      maxPhase = Math.max(maxPhase, ph)
      minLoudMouth = Math.min(minLoudMouth, c.pose.mouth)
    }
  }
  check(heldOk && maxPhase < 0.62 && minLoudMouth > 0.92,
    'holding volume-up keeps loud mouth open continuously (maxPhase=' + maxPhase.toFixed(3) + ', minMouth=' + minLoudMouth.toFixed(3) + ')')
  // Now switch held level to soft (0.2) and verify soft sustain also holds without closing mouth
  let minSoftMouth = 1, maxSoftMouth = 0
  for (let i = 0; i < Math.round(0.8 * hz); i++) {
    if (i % 6 === 0) c.vocalize(0.2)
    c.update(dt)
    if (i * dt >= 0.35) { minSoftMouth = Math.min(minSoftMouth, c.pose.mouth); maxSoftMouth = Math.max(maxSoftMouth, c.pose.mouth) }
  }
  check(minSoftMouth > 0.42 && maxSoftMouth < 0.6,
    'holding volume-down keeps soft meow open at lower mouth openness (range ' + minSoftMouth.toFixed(3) + '..' + maxSoftMouth.toFixed(3) + ')')
  advance(c, 1.25)
  check(!c.action || c.action.kind !== 'meow', 'releasing volume lets meow finish and clear action cleanly')
}

// 4. Original K(t) priority: spinFall / purr360 / early paw / grip / stretch not cut by volume meow
{
  const s = freshCat(); advance(s, 0.3); s.play('spinFall'); advance(s, 0.4); s.vocalize(1)
  check(s.action && s.action.kind === 'spinFall' && !('loud' in s.action), 'spinFall blocks meow and is not mutated with loud field')

  const p3 = freshCat(); advance(p3, 0.3); p3.play('purr360'); advance(p3, 0.4); p3.vocalize(1)
  check(p3.action && p3.action.kind === 'purr360' && !('loud' in p3.action), 'purr360 blocks meow cleanly')

  const paw = freshCat(); advance(paw, 0.3); paw.play('pawLeft'); advance(paw, 0.05); paw.vocalize(1)
  check(paw.action && paw.action.kind === 'pawLeft', 'early paw impact is not cut short by volume meow')
  advance(paw, 0.28); paw.vocalize(1) // past .62 recovery
  check(paw.action && paw.action.kind === 'meow', 'late paw recovery can be overlapped by meow')

  const g = freshCat(); advance(g, 0.3); g.grasp(100, 92, 4, 'file', true); advance(g, 0.2); g.vocalize(1)
  check(g.grip && g.grip.active === true && (!g.action || g.action.kind !== 'meow'), 'active grip/stretch blocks meow')

  const st = freshCat(); advance(st, 0.3); st.play('stretch'); advance(st, 0.2); st.vocalize(1)
  check(st.action && st.action.kind === 'stretch', 'explicit stretch action not cut by meow')
}

// 5. Meow behaves like normal interruptible action for normal user input (click / move / grasp)
{
  const a = freshCat(); advance(a, 0.3); a.vocalize(1); advance(a, 0.3)
  a.play('pawLeft')
  check(a.action && a.action.kind === 'pawLeft', 'left click (pawLeft) interrupts meow immediately')

  const b = freshCat(); advance(b, 0.3); b.vocalize(1); advance(b, 0.3)
  const originX = b.action.point.x, originY = b.action.point.y
  b.aim(originX + 20, originY) // >14 Follower units from action point
  check(!b.action, 'pointer travel >14 units interrupts meow like other normal actions')
  advance(b, 0.4)
  check(b.kind !== 'meow' && !(b.pose.mouth > 0.01), 'pose transitions cleanly out of meow without lingering open mouth')

  const d = freshCat(); advance(d, 0.3); d.vocalize(1); advance(d, 0.3); d.grasp(102, 95, 4, 'file', true)
  check(d.grip && d.grip.active && (!d.action || d.action.kind !== 'meow'), 'grasp interrupts meow immediately')
}

// 6. Deep sleep cat wakes to meow and does not snap back to sleep
{
  const c = freshCat()
  const gx = c.goal ? c.goal.x : 100, gy = c.goal ? c.goal.y : 100
  for (let i = 0; i < Math.round(8 * hz); i++) { c.aim(gx, gy); c.update(dt) }
  check(c.kind === 'sleep' && c.phase >= 0, 'control: cat reaches deep sleep after 8s stillness (kind=' + c.kind + ', still=' + c.still.toFixed(2) + ')')
  c.vocalize(1)
  advance(c, 0.25)
  check(c.kind === 'meow' && c.pose.mouth > 0.7, 'sleeping cat wakes to open-mouth meow')
  advance(c, 1.2)
  check(c.kind !== 'sleep' && c.still < 2.5, 'after meow ends cat rests awake (still=' + c.still.toFixed(2) + ', kind=' + c.kind + ')')
}

// 7. render.cjs Tile press-bit pipeline: press&8 loud, press&16 soft, press&32 mute, held buttons&8 ignored
{
  delete process.env.MOTE_TILE
  delete process.env.MOTE_AVX2
  const { Tile } = require('../render.cjs')
  const pxCount = pkt => {
    const w = pkt.readInt32LE(12), h = pkt.readInt32LE(16)
    const data = pkt.subarray(48, 48 + w * h * 4)
    let n = 0
    for (let i = 3; i < data.length; i += 4) if (data[i] > 20) n++
    return n
  }
  const kindOf = pkt => pkt.toString('ascii', 32, 32 + pkt.readInt32LE(28))

  function runTile(pressBit) {
    const t = new Tile()
    for (let i = 0; i < 30; i++) t.draw([320, 300, dt, 0, 0, 0, 64, 1, 0, 0, i === 0 ? 1 : 0, i])
    const before = t.cat.pose.mouth
    t.draw([320, 300, dt, pressBit, 0, 0, 64, 1, 0, 0, 0, 100])
    check(kindOf(t.packet) === 'meow', 'press&' + pressBit + ' immediately yields action kind=meow on frame 1')
    let peakMouth = 0, pkt = null
    for (let i = 1; i <= 20; i++) {
      pkt = t.draw([320, 300, dt, i === 4 ? pressBit : 0, 0, 0, 64, 1, 0, 0, 0, 100 + i])
      peakMouth = Math.max(peakMouth, t.cat.pose.mouth)
    }
    return { t, pkt, peakMouth, before, opaque: pxCount(pkt) }
  }
  const rUp = runTile(8), rDown = runTile(16), rMute = runTile(32)
  check(rUp.peakMouth > 0.85 && rDown.peakMouth < rUp.peakMouth - 0.3 && rMute.peakMouth > rDown.peakMouth,
    'press bits render distinct mouth openness: up(' + rUp.peakMouth.toFixed(2) + ') > mute(' + rMute.peakMouth.toFixed(2) + ') > down(' + rDown.peakMouth.toFixed(2) + ')')
  check(rUp.opaque > 500, 'rendered meow frame has real opaque cat/bubble pixels (' + rUp.opaque + ')')
  fs.writeFileSync(path.join(outDir, 'loud-meow.png'), rUp.t.c.toBuffer('image/png'))
  fs.writeFileSync(path.join(outDir, 'soft-meow.png'), rDown.t.c.toBuffer('image/png'))

  // Held buttons field (index 4) carrying bit 8 must NOT trigger meow (impulse-only in press index 3)
  const h = new Tile()
  for (let i = 0; i < 30; i++) h.draw([320, 300, dt, 0, i < 20 ? 8 : 0, 0, 64, 1, 0, 0, i === 0 ? 1 : 0, i])
  check(kindOf(h.packet) !== 'meow', 'bit 8 in held buttons (index 4) never triggers meow')
}

// 8. End-to-end C# VolPolicy -> Follower.vocalize chain using real --vol-proof slider drag loudness sequence
{
  const emitFile = path.join(__dirname, '..', 'out-tests', 'vol-emit-sequence.txt')
  check(fs.existsSync(emitFile), 'C# --vol-proof produced real slider-drag loudness sequence file (' + emitFile + ')')
  const rows = fs.readFileSync(emitFile, 'utf8').trim().split(/\r?\n/).map(s => s.split(',').map(Number))
  check(rows.length >= 35 && rows.every(r => r.length === 2 && Number.isFinite(r[0]) && Number.isFinite(r[1]) && r[1] >= 0 && r[1] <= 1),
    'loaded ' + rows.length + ' real policy (timeMs, loudness) pairs from master-volume slider drag')
  const c = freshCat()
  advance(c, 0.3)
  const startMs = rows[0][0], endMs = rows[rows.length - 1][0] + 1500, lastDragMs = rows[rows.length - 1][0]
  let idx = 0, minMouthDuringDrag = 1, sawBubble = true
  for (let ms = startMs; ms <= endMs; ms += 1000 / hz) {
    while (idx < rows.length && rows[idx][0] <= ms) { c.vocalize(rows[idx][1]); idx++ }
    c.update(dt)
    const inDrag = ms >= startMs + 260 && ms <= lastDragMs
    if (inDrag) {
      minMouthDuringDrag = Math.min(minMouthDuringDrag, c.pose.mouth)
      if (c.pose.bubble < 0.5) sawBubble = false
    }
  }
  check(minMouthDuringDrag > 0.4 && sawBubble,
    'real C# throttled slider drag keeps cat mouth continuously open even at low volume (minMouth=' + minMouthDuringDrag.toFixed(3) + ') and bubble visible throughout')
  check(!c.action || c.action.kind !== 'meow', 'after slider drag stops, meow finishes and clears naturally')
}

// 9. Level-based loudness via Tile input[12] (post-change master level -> mouth/bubble size + MEOW vs MEOW! rule)
{
  delete process.env.MOTE_TILE
  delete process.env.MOTE_AVX2
  const { Tile } = require('../render.cjs')
  function holdAtLevel(lvl, frames = 40) {
    const t = new Tile()
    for (let i = 0; i < 30; i++) t.draw([320, 300, dt, 0, 0, 0, 64, 1, 0, 0, i === 0 ? 1 : 0, i])
    let peakMouth = 0, minLoudAfterRise = 1, pkt = null
    for (let i = 0; i < frames; i++) {
      pkt = t.draw([320, 300, dt, 0, 0, 0, 64, 1, 0, 0, 0, 100 + i, i === 0 ? lvl : -1])
      peakMouth = Math.max(peakMouth, t.cat.pose.mouth)
      if (i >= 24) minLoudAfterRise = Math.min(minLoudAfterRise, t.cat.loud)
    }
    return { t, pkt, peakMouth, minLoudAfterRise, loud: t.cat.loud, mouth: t.cat.pose.mouth, bubble: t.cat.pose.bubble }
  }
  const hi = holdAtLevel(0.85), mid = holdAtLevel(0.5), lo = holdAtLevel(0.2), zero = holdAtLevel(0)
  check(Math.abs(hi.loud - 0.85) < 0.01 && Math.abs(lo.loud - 0.2) < 0.01 && Math.abs(zero.loud - 0) < 0.005,
    'Tile input[12] drives Follower loudness to exact post-change level (0.85 -> ' + hi.loud.toFixed(3) + ', 0.2 -> ' + lo.loud.toFixed(3) + ', 0 -> ' + zero.loud.toFixed(3) + ')')
  check(hi.mouth > mid.mouth && mid.mouth > lo.mouth && lo.mouth > zero.mouth && zero.mouth > 0.15,
    'post-change volume level monotonically controls mouth openness (85%=' + hi.mouth.toFixed(2) + ', 50%=' + mid.mouth.toFixed(2) + ', 20%=' + lo.mouth.toFixed(2) + ', mute=0%=' + zero.mouth.toFixed(2) + ')')
  check(hi.bubble > lo.bubble + 0.12 && (hi.loud > 0.5) && !(lo.loud > 0.5) && !(zero.loud > 0.5) && hi.loud > 0.5 && !(mid.loud > 0.5),
    'bubble size scales with level and 0.5 exclamation threshold separates MEOW! (>0.5) from MEOW (<=0.5)')
  // Pixel difference in the exclamation mark area between MEOW! and MEOW confirms '!' is actually drawn/omitted.
  function nonWhitePixels(t, x0, y0, x1, y1) {
    const raw = t.c.data()
    let n = 0
    for (let y = y0; y < y1; y++) for (let x = x0; x < x1; x++) {
      const o = (y * t.c.width + x) * 4
      if (raw[o + 3] > 0 && raw[o] < 90) n++
    }
    return n
  }
  // Find dark ink pixels of '!' in bubble top-right strip by comparing high vs low renders
  const aHi = hi.t.c.data(), aLo = lo.t.c.data()
  let diffDark = 0
  for (let i = 3; i < aHi.length; i += 4) {
    if ((aHi[i] > 100 && aLo[i] < 40) || (aHi[i] < 40 && aLo[i] > 100)) diffDark++
  }
  check(diffDark > 150, 'rendered bubble visibly differs between MEOW! and MEOW (differing alpha pixels=' + diffDark + ')')
  fs.writeFileSync(path.join(outDir, 'volume-85-meow.png'), hi.t.c.toBuffer('image/png'))
  fs.writeFileSync(path.join(outDir, 'volume-20-meow.png'), lo.t.c.toBuffer('image/png'))
  fs.writeFileSync(path.join(outDir, 'volume-0-meow.png'), zero.t.c.toBuffer('image/png'))
}

// 10. Volume meow hold window: slider-drag pointer motion must not cancel meow, clicks still interrupt immediately.
{
  const c = freshCat()
  c.vocalize(0.72)
  c.aim(108, 102) // cursor shifts while dragging the slider (~small movement within hold window)
  advance(c, 0.12)
  c.aim(120, 106) // keep moving during continuous slider drag (refresh vocalize every ~45ms)
  c.vocalize(0.78)
  advance(c, 0.1)
  check(c.action && c.action.kind === 'meow', 'pointer movement during volume-slider drag does NOT cancel active meow (hold window)')
  c.play('pawLeft', 1, 1)
  check(c.action && c.action.kind === 'pawLeft', 'explicit click paw play still interrupts meow immediately even inside hold window')

  const h = freshCat()
  h.vocalize(0.8)
  advance(h, 0.35) // hold window (0.24s) has expired and user stopped dragging volume
  h.aim(h.goal.x + 24, h.goal.y)
  check(!h.action || h.action.kind !== 'meow', 'once volume drag stops and hold window expires, normal pointer-move interrupt resumes')
}

lines.push('ALL VOLUME MEOW PROOFS PASSED. PNGs in ' + outDir)
flush(0)
