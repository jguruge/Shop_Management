// Marks each searched word inside a piece of text
export function Highlight({ text, words }: { text: string; words: string[] }) {
  const parts = words.filter((w) => w.length > 1).map((w) => w.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'))
  if (parts.length === 0) return <>{text}</>
  const pattern = new RegExp(`(${parts.join('|')})`, 'gi')
  return <>{text.split(pattern).map((piece, i) => (i % 2 === 1 ? <mark key={i}>{piece}</mark> : piece))}</>
}
