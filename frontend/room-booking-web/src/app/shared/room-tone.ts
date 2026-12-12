/** The colour story of a room (`tone-0` … `tone-4` in styles.css), stable per room id. */
export function roomTone(roomId: number): string {
  return `tone-${(((roomId - 1) % 5) + 5) % 5}`;
}
