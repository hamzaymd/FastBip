/**
 * Looping three-note bell chime built with the Web Audio API: no audio file to
 * download, and it keeps sounding for as long as the banner is on screen.
 *
 * Browsers only start audio after a user gesture, so `unlockAlarm` is wired to
 * the first tap/key press of the page. A device that never saw a gesture (or a
 * browser that refuses Web Audio) simply stays silent and relies on the
 * system notification and vibration.
 */

type AudioContextCtor = typeof AudioContext

/** One rising bell phrase, in seconds from the start of the phrase. */
const PHRASE = [
  { frequency: 659.25, at: 0 }, // E5
  { frequency: 880, at: 0.16 }, // A5
  { frequency: 1318.51, at: 0.32 }, // E6
]

const NOTE_SECONDS = 0.5
const LOOP_MS = 1700

/** Short rising pair of notes: "notifications are armed". */
const CHIME = [
  { frequency: 783.99, at: 0 }, // G5
  { frequency: 1046.5, at: 0.14 }, // C6
]

const CHIME_SECONDS = 0.24

let context: AudioContext | null = null
let timer: number | null = null
let ringing = false
let wakeBuffer: AudioBuffer | null = null

function audioContext(): AudioContext | null {
  if (context) return context

  const Ctor =
    window.AudioContext ??
    (window as unknown as { webkitAudioContext?: AudioContextCtor })
      .webkitAudioContext

  if (!Ctor) return null

  try {
    context = new Ctor()
  } catch {
    context = null
  }

  return context
}

/**
 * iPhone Safari only unlocks audio when a sound starts inside the tap. A short
 * silent buffer costs nothing and makes the unlock reliable there.
 */
function playSilentBuffer(ctx: AudioContext): void {
  try {
    if (!wakeBuffer || wakeBuffer.sampleRate !== ctx.sampleRate) {
      wakeBuffer = ctx.createBuffer(
        1,
        Math.max(1, Math.floor(ctx.sampleRate * 0.05)),
        ctx.sampleRate,
      )
    }

    const source = ctx.createBufferSource()
    source.buffer = wakeBuffer
    source.connect(ctx.destination)
    source.start(0)
  } catch {
    // Unlocking still works through resume() on browsers without buffers.
  }
}

/** Call from a real user gesture so later alarms are allowed to play. */
export function unlockAlarm(): void {
  const ctx = audioContext()
  if (!ctx) return

  if (ctx.state !== 'running') {
    void ctx.resume().catch(() => undefined)
  }

  playSilentBuffer(ctx)
}

/**
 * Plays one soft bell-like note: a sine carrier plus a quieter octave for the
 * metallic ring, with a quick attack and a long fade so it never clicks.
 */
function note(
  ctx: AudioContext,
  frequency: number,
  at: number,
  duration: number,
  volume: number,
): void {
  for (const [ratio, level, type] of [
    [1, volume, 'sine'],
    [2.01, volume * 0.28, 'triangle'],
  ] as const) {
    const oscillator = ctx.createOscillator()
    const gain = ctx.createGain()
    const start = at + 0.015

    oscillator.type = type
    oscillator.frequency.value = frequency * ratio

    gain.gain.setValueAtTime(0.0001, start)
    gain.gain.exponentialRampToValueAtTime(level, start + 0.025)
    gain.gain.exponentialRampToValueAtTime(0.0001, start + duration)

    oscillator.connect(gain)
    gain.connect(ctx.destination)
    oscillator.start(start)
    oscillator.stop(start + duration + 0.05)
  }
}

function phrase(ctx: AudioContext): void {
  const start = ctx.currentTime

  for (const tone of PHRASE) {
    note(ctx, tone.frequency, start + tone.at, NOTE_SECONDS, 0.3)
  }
}

/**
 * One-off confirmation chime, played when this device is fully armed. It is
 * deliberately different from the alert phrase so a working setup is recognisable.
 */
export function playChime(): void {
  const ctx = audioContext()
  if (!ctx) return

  unlockAlarm()

  const start = ctx.currentTime

  for (const tone of CHIME) {
    note(ctx, tone.frequency, start + tone.at, CHIME_SECONDS, 0.22)
  }
}

/** Starts the alert chime and returns the function that stops it. */
export function startAlarm(): () => void {
  const ctx = audioContext()
  if (!ctx) return stopAlarm

  if (timer !== null) {
    window.clearInterval(timer)
    timer = null
  }

  ringing = true

  const play = () => {
    if (!ringing) return

    // iOS suspends the audio context when the page goes to the background or
    // the screen locks. Try to resume before every phrase; the next tap also
    // unlocks it, so the alarm starts as soon as the user returns.
    if (ctx.state === 'running') {
      phrase(ctx)
      return
    }

    void ctx
      .resume()
      .then(() => {
        if (ringing && ctx.state === 'running') phrase(ctx)
      })
      .catch(() => undefined)
  }

  play()
  timer = window.setInterval(play, LOOP_MS)

  return stopAlarm
}

export function stopAlarm(): void {
  ringing = false

  if (timer !== null) {
    window.clearInterval(timer)
    timer = null
  }
}
