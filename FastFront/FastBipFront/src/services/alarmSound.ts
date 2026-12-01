/**
 * Looping two-tone alarm built with the Web Audio API: no audio file to
 * download, and it keeps sounding for as long as the banner is on screen.
 *
 * Browsers only start audio after a user gesture, so `unlockAlarm` is wired to
 * the first tap/key press of the page. A device that never saw a gesture (or a
 * browser that refuses Web Audio) simply stays silent and relies on the
 * system notification and vibration.
 */

type AudioContextCtor = typeof AudioContext

/** One rising/falling siren burst, in seconds from the start of the burst. */
const TONES = [
  { frequency: 988, at: 0 },
  { frequency: 740, at: 0.34 },
  { frequency: 988, at: 0.68 },
  { frequency: 740, at: 1.02 },
]

const TONE_SECONDS = 0.3
const LOOP_MS = 1450

/** Short rising pair of notes: "notifications are armed". */
const CHIME = [
  { frequency: 880, at: 0 },
  { frequency: 1318.5, at: 0.16 },
]

const CHIME_SECONDS = 0.22

let context: AudioContext | null = null
let timer: number | null = null
let ringing = false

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

/** Call from a real user gesture so later alarms are allowed to play. */
export function unlockAlarm(): void {
  const ctx = audioContext()

  if (ctx && ctx.state === 'suspended') {
    void ctx.resume().catch(() => undefined)
  }
}

function burst(ctx: AudioContext): void {
  const start = ctx.currentTime + 0.02

  for (const tone of TONES) {
    const oscillator = ctx.createOscillator()
    const gain = ctx.createGain()
    const at = start + tone.at

    oscillator.type = 'square'
    oscillator.frequency.value = tone.frequency

    // Short attack and tail so the square wave reads as a siren, not a click.
    gain.gain.setValueAtTime(0.0001, at)
    gain.gain.exponentialRampToValueAtTime(0.32, at + 0.02)
    gain.gain.exponentialRampToValueAtTime(0.0001, at + TONE_SECONDS)

    oscillator.connect(gain)
    gain.connect(ctx.destination)
    oscillator.start(at)
    oscillator.stop(at + TONE_SECONDS + 0.05)
  }
}

/**
 * One-off confirmation chime, played when this device is fully armed. It is
 * deliberately different from the siren so a working setup is recognisable.
 */
export function playChime(): void {
  const ctx = audioContext()
  if (!ctx) return

  unlockAlarm()

  const start = ctx.currentTime + 0.02

  for (const tone of CHIME) {
    const oscillator = ctx.createOscillator()
    const gain = ctx.createGain()
    const at = start + tone.at

    oscillator.type = 'triangle'
    oscillator.frequency.value = tone.frequency

    gain.gain.setValueAtTime(0.0001, at)
    gain.gain.exponentialRampToValueAtTime(0.25, at + 0.02)
    gain.gain.exponentialRampToValueAtTime(0.0001, at + CHIME_SECONDS)

    oscillator.connect(gain)
    gain.connect(ctx.destination)
    oscillator.start(at)
    oscillator.stop(at + CHIME_SECONDS + 0.05)
  }
}

/** Starts the siren and returns the function that stops it. */
export function startAlarm(): () => void {
  const ctx = audioContext()
  if (!ctx) return stopAlarm

  unlockAlarm()

  if (timer !== null) window.clearInterval(timer)

  ringing = true
  burst(ctx)

  if (timer === null) {
    timer = window.setInterval(() => {
      if (ringing) burst(ctx)
    }, LOOP_MS)
  }

  return stopAlarm
}

export function stopAlarm(): void {
  ringing = false

  if (timer !== null) {
    window.clearInterval(timer)
    timer = null
  }
}
