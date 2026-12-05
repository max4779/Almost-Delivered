// Original, deterministic title theme for Almost Delivered.
// Run: node Tools/generate_title_theme.js
// 132 BPM, 16 bars, G major. All sounds are synthesized here; no samples are used.
const fs = require('fs');
const path = require('path');

const SAMPLE_RATE = 44100;
const BPM = 132;
const BEAT = 60 / BPM;
const BARS = 16;
const LENGTH = Math.round(BARS * 4 * BEAT * SAMPLE_RATE);
const left = new Float32Array(LENGTH);
const right = new Float32Array(LENGTH);
let randomState = 0x4a594f4b;

function noise() {
  randomState = (Math.imul(1664525, randomState) + 1013904223) >>> 0;
  return randomState / 2147483648 - 1;
}
function seconds(beats) { return beats * BEAT; }
function frequency(midi) { return 440 * Math.pow(2, (midi - 69) / 12); }
function place(time, duration, volume, pan, synth) {
  const first = Math.max(0, Math.round(time * SAMPLE_RATE));
  const count = Math.min(LENGTH - first, Math.round(duration * SAMPLE_RATE));
  const l = Math.sqrt((1 - pan) * .5) * volume;
  const r = Math.sqrt((1 + pan) * .5) * volume;
  for (let i = 0; i < count; i++) {
    const sample = synth(i / SAMPLE_RATE, i / Math.max(1, count - 1), duration);
    left[first + i] += sample * l;
    right[first + i] += sample * r;
  }
}
function envelope(t, duration, attack, release) {
  return Math.min(1, t / attack) * Math.min(1, (duration - t) / release);
}
function note(beat, beats, midi, volume, pan, voice) {
  const duration = seconds(beats);
  const hz = frequency(midi);
  place(seconds(beat), duration, volume, pan, (t) => {
    const phase = 2 * Math.PI * hz * t;
    const gate = envelope(t, duration, voice === 'pad' ? .022 : .004,
      voice === 'pad' ? .13 : .045);
    if (voice === 'bass') {
      const body = .78 * Math.sin(phase) + .18 * Math.sin(2 * phase) +
        .055 * Math.sin(3 * phase);
      return body * gate * (.64 + .36 * Math.exp(-t * 8));
    }
    if (voice === 'pad') {
      const shimmer = .53 * Math.sin(phase) + .29 * Math.sin(2 * phase) +
        .12 * Math.sin(3 * phase) + .07 * Math.sin(phase * 1.004);
      return shimmer * gate * (.85 + .15 * Math.sin(t * 3));
    }
    if (voice === 'pluck') {
      return (.75 * Math.sin(phase) + .2 * Math.sin(2 * phase) +
        .08 * Math.sin(3 * phase)) * gate * Math.exp(-t * 8);
    }
    if (voice === 'bell') {
      return (.67 * Math.sin(phase) + .19 * Math.sin(2.01 * phase) +
        .11 * Math.sin(3.93 * phase)) * gate * Math.exp(-t * 5.5);
    }
    // A bright but rounded synthetic whistle, like a company safety jingle.
    const wobble = 1 + .003 * Math.sin(2 * Math.PI * 5.5 * t);
    return (.7 * Math.sin(phase * wobble) + .18 * Math.sin(2 * phase * wobble) +
      .055 * Math.sin(3 * phase)) * gate * (.72 + .28 * Math.exp(-t * 4));
  });
}
function kick(beat, volume = 1) {
  place(seconds(beat), .34, .47 * volume, 0, (t) => {
    const phase = 2 * Math.PI * (48 * t + 42 * (1 - Math.exp(-t * 28)) / 28);
    return (Math.sin(phase) + .14 * noise() * Math.exp(-t * 95)) *
      Math.exp(-t * 16) * Math.min(1, t * 340);
  });
}
function snare(beat, volume = 1) {
  place(seconds(beat), .23, .23 * volume, -.08, (t) => {
    const bright = noise() * Math.exp(-t * 22);
    const tone = Math.sin(2 * Math.PI * 180 * t) * Math.exp(-t * 30);
    return (.66 * bright + .34 * tone) * Math.min(1, t * 400);
  });
}
function hat(beat, volume = 1, pan = .25) {
  let previous = 0;
  place(seconds(beat), .09, .12 * volume, pan, (t) => {
    const n = noise();
    const high = n - previous * .83;
    previous = n;
    return high * Math.exp(-t * 68);
  });
}
function click(beat) {
  place(seconds(beat), .045, .07, -.45, (t) =>
    noise() * Math.exp(-t * 180));
}

// Rhythm: deliberate gaps keep the title scene from sounding like constant combat.
for (let bar = 0; bar < BARS; bar++) {
  const start = bar * 4;
  for (let step = 0; step < 8; step++) {
    hat(start + step * .5, step % 2 ? .72 : .46, step % 2 ? .3 : -.3);
  }
  kick(start);
  kick(start + 2, .88);
  if (bar % 4 !== 3) kick(start + 3.5, .44);
  snare(start + 1);
  snare(start + 3);
  click(start + 1.75);
  click(start + 3.75);
}

// G - D - Em - C: a sunny corporate progression with a little minor-key unease.
const chords = [
  { bass: 43, notes: [55, 59, 62], arp: [67, 71, 74, 71] },
  { bass: 38, notes: [54, 57, 62], arp: [66, 69, 74, 69] },
  { bass: 40, notes: [52, 55, 59], arp: [64, 67, 71, 67] },
  { bass: 36, notes: [52, 55, 60], arp: [64, 67, 72, 67] },
];
for (let bar = 0; bar < BARS; bar++) {
  const chord = chords[bar % 4];
  const start = bar * 4;
  [0, .75, 1.5, 2.5, 3.25].forEach((offset, i) => {
    const pitch = chord.bass + (i === 2 ? 12 : i === 4 ? 7 : 0);
    note(start + offset, i === 4 ? .65 : .68, pitch,
      i === 0 ? .39 : .29, -.12, 'bass');
  });
  [0, 2].forEach((offset) => chord.notes.forEach((pitch, i) =>
    note(start + offset, 1.66, pitch, .095, -.34 + i * .35, 'pad')));
  for (let beat = 0; beat < 4; beat++) {
    note(start + beat + .5, .43, chord.arp[beat], .15,
      beat % 2 ? .48 : -.48, 'pluck');
  }
}

// Four-bar hook, repeated with small changes so it stays recognizable.
const melody = [
  [[0,.5,67],[.5,.5,71],[1,1,74],[2,.5,71],[2.5,.5,69],[3,1,67]],
  [[0,.5,66],[.5,.5,69],[1,1,74],[2,.5,76],[2.5,.5,74],[3,1,69]],
  [[0,.5,64],[.5,.5,67],[1,.5,71],[1.5,.5,67],[2,.5,64],[2.5,.5,67],[3,1,71]],
  [[0,.5,72],[.5,.5,71],[1,.5,69],[1.5,.5,67],[2,1,69],[3,1,67]],
];
for (let cycle = 0; cycle < 4; cycle++) {
  for (let bar = 0; bar < 4; bar++) {
    for (const [offset, duration, pitch] of melody[bar]) {
      const ending = cycle === 3 && bar === 3 && offset === 3;
      note(cycle * 16 + bar * 4 + offset, duration * .92,
        ending ? 74 : pitch, .27, .08, 'lead');
    }
  }
  // Tiny equipment-status motif, rather than a borrowed sample or melody.
  note(cycle * 16 + 15, .22, 86, .12, .63, 'bell');
  note(cycle * 16 + 15.5, .28, 83, .11, .63, 'bell');
}

// Give the last eight bars a lift without changing the main hook.
for (let bar = 8; bar < 16; bar++) {
  const chord = chords[bar % 4];
  note(bar * 4 + 1.5, .25, chord.arp[1] + 12, .09, .65, 'bell');
  note(bar * 4 + 3.5, .25, chord.arp[3] + 12, .08, .65, 'bell');
}

// Short stereo echoes lend the synthetic instruments some space.
const delay = Math.round(seconds(.375) * SAMPLE_RATE);
for (let i = LENGTH - 1; i >= delay; i--) {
  left[i] += right[i - delay] * .082;
  right[i] += left[i - delay] * .078;
}
let peak = 0;
for (let i = 0; i < LENGTH; i++) {
  // Gentle bus saturation catches drum transients.
  left[i] = Math.tanh(left[i] * .88);
  right[i] = Math.tanh(right[i] * .88);
  peak = Math.max(peak, Math.abs(left[i]), Math.abs(right[i]));
}
const scale = .83 / Math.max(peak, .83);
const buffer = Buffer.alloc(44 + LENGTH * 4);
buffer.write('RIFF', 0);
buffer.writeUInt32LE(buffer.length - 8, 4);
buffer.write('WAVEfmt ', 8);
buffer.writeUInt32LE(16, 16);
buffer.writeUInt16LE(1, 20);
buffer.writeUInt16LE(2, 22);
buffer.writeUInt32LE(SAMPLE_RATE, 24);
buffer.writeUInt32LE(SAMPLE_RATE * 4, 28);
buffer.writeUInt16LE(4, 32);
buffer.writeUInt16LE(16, 34);
buffer.write('data', 36);
buffer.writeUInt32LE(LENGTH * 4, 40);
for (let i = 0; i < LENGTH; i++) {
  buffer.writeInt16LE(Math.round(Math.max(-1, Math.min(1, left[i] * scale)) * 32767), 44 + i * 4);
  buffer.writeInt16LE(Math.round(Math.max(-1, Math.min(1, right[i] * scale)) * 32767), 46 + i * 4);
}
const target = path.join(__dirname, '..', 'Assets', 'AlmostDelivered', 'Resources',
  'Frontend', 'TitleTheme.wav');
fs.mkdirSync(path.dirname(target), { recursive: true });
fs.writeFileSync(target, buffer);
console.log(`${target}\n${(LENGTH / SAMPLE_RATE).toFixed(2)} sec | peak ${peak.toFixed(3)} | ${buffer.length} bytes`);
