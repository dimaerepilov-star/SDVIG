// Export the same offline test sounds as the browser client. No running server needed.
import { mkdirSync, writeFileSync } from 'node:fs';
import { sampleRate, synthesize, footfalls } from '../../Client/foley.js';

const folder = new URL('../../UnityYard/Assets/Sdvig/Art/Audio/', import.meta.url);
mkdirSync(folder, { recursive: true });

for (const name of ['room', 'step', 'latch', 'rollers', 'ks-m', 'ks-k', 'ks-d', 'cloth', 'hit', 'burst', 'shift', 'edit', 'ui', 'bad', 'ok', ...footfalls, 'gate']) {
  const pcm = synthesize(name);
  const bytes = pcm.length * 2;
  const wav = Buffer.alloc(44 + bytes);
  wav.write('RIFF');
  wav.writeUInt32LE(36 + bytes, 4);
  wav.write('WAVEfmt ', 8);
  wav.writeUInt32LE(16, 16);
  wav.writeUInt16LE(1, 20);
  wav.writeUInt16LE(1, 22);
  wav.writeUInt32LE(sampleRate, 24);
  wav.writeUInt32LE(sampleRate * 2, 28);
  wav.writeUInt16LE(2, 32);
  wav.writeUInt16LE(16, 34);
  wav.write('data', 36);
  wav.writeUInt32LE(bytes, 40);
  pcm.forEach((v, i) => wav.writeInt16LE(Math.round(32767 * v), 44 + 2 * i));
  writeFileSync(new URL(name + '.wav', folder), wav);
  console.log(name, pcm.length / sampleRate, 'seconds');
}
