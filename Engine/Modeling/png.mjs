// Pixels -> bytes of a .png.
import { deflateSync, crc32 } from 'node:zlib';

/** pixels: 8 bits per channel, 3 (RGB) or 4 (RGBA) channels, row by row. level: 1 = fast, 9 = small. */
export function png(width, height, channels, pixels, level) {
  const line = width * channels, rows = Buffer.alloc((line + 1) * height); // each row begins with the number of its filter, 0
  for (let y = 0; y < height; y++) rows.set(pixels.subarray(y * line, (y + 1) * line), y * (line + 1) + 1);
  const header = Buffer.alloc(13);
  header.writeUInt32BE(width, 0);
  header.writeUInt32BE(height, 4);
  header.set([8, { 3: 2, 4: 6 }[channels], 0, 0, 0], 8);
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', header), chunk('IDAT', deflateSync(rows, { level })), chunk('IEND', Buffer.alloc(0))]);
}

function chunk(type, data) {
  const body = Buffer.concat([Buffer.from(type), data]), all = Buffer.alloc(body.length + 8);
  all.writeUInt32BE(data.length, 0);
  all.set(body, 4);
  all.writeUInt32BE(crc32(body), body.length + 4);
  return all;
}
