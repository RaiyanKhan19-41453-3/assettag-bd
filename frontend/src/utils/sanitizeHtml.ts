/**
 * Minimal allow-list sanitiser for server-generated printable HTML.
 * Scripts, event handlers, external styles and dangerous URLs are removed so
 * a receipt can be rendered inline without executing arbitrary markup.
 */
const ALLOWED_TAGS = new Set([
  'div', 'span', 'p', 'br', 'hr', 'strong', 'b', 'em', 'i', 'u', 'small',
  'h1', 'h2', 'h3', 'h4', 'ul', 'ol', 'li', 'table', 'thead', 'tbody',
  'tr', 'th', 'td', 'img'
])

const ALLOWED_ATTRIBUTES = new Set(['class', 'src', 'alt', 'width', 'height', 'colspan'])

function isSafeImageSource(value: string): boolean {
  const source = value.trim()
  if (/^(https?:\/\/|\/)/i.test(source)) return true
  // Match the photo-proof data URLs the kiosk receipt generator emits. SVG is
  // deliberately excluded: it can carry scripts even inside an <img>.
  return /^data:image\/(?:png|jpe?g|gif|webp|bmp|avif);base64,[a-z0-9+/=\s]+$/i.test(source)
}

export function sanitizePrintableHtml(html: string | null | undefined): string {
  if (!html || typeof DOMParser === 'undefined') return ''
  const document = new DOMParser().parseFromString(html, 'text/html')

  // The snapshot contains every descendant up front, so unwrapped elements are
  // still visited and validated in their new position.
  for (const element of Array.from(document.body.querySelectorAll('*'))) {
    const tag = element.tagName.toLowerCase()
    if (!ALLOWED_TAGS.has(tag)) {
      element.replaceWith(...Array.from(element.childNodes))
      continue
    }
    for (const attribute of Array.from(element.attributes)) {
      const name = attribute.name.toLowerCase()
      if (!ALLOWED_ATTRIBUTES.has(name) || (name === 'src' && !isSafeImageSource(attribute.value))) {
        element.removeAttribute(attribute.name)
      }
    }
  }

  return document.body.innerHTML
}
