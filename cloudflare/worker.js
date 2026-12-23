// nova-astro.app: static files, with www redirected to the bare domain and byte ranges for the video.
export default {
  async fetch(request, env) {
    const url = new URL(request.url)
    if (url.hostname === 'www.nova-astro.app') {
      url.hostname = 'nova-astro.app'
      return Response.redirect(url.toString(), 301)
    }
    if (url.pathname.endsWith('.mp4') && request.method === 'GET') return video(request, env)
    return env.ASSETS.fetch(request)
  },
}

// Static assets always answer with the whole file, but Safari only plays a video, and browsers only
// seek in one, when the server answers byte ranges.
async function video(request, env) {
  const file = await env.ASSETS.fetch(request)
  if (file.status !== 200) return file
  const headers = new Headers(file.headers)
  headers.set('Accept-Ranges', 'bytes')
  const range = /^bytes=(\d*)-(\d*)$/.exec(request.headers.get('Range') ?? '')
  if (!range || (!range[1] && !range[2]) || request.headers.has('If-Range')) return new Response(file.body, { headers })

  const bytes = await file.arrayBuffer()
  const size = bytes.byteLength
  const start = range[1] ? Number(range[1]) : Math.max(0, size - Number(range[2]))
  const end = range[1] && range[2] ? Math.min(Number(range[2]), size - 1) : size - 1
  if (start >= size || start > end) {
    headers.set('Content-Range', `bytes */${size}`)
    headers.delete('Content-Length')
    return new Response(null, { status: 416, headers })
  }
  headers.set('Content-Range', `bytes ${start}-${end}/${size}`)
  headers.set('Content-Length', String(end - start + 1))
  return new Response(bytes.slice(start, end + 1), { status: 206, headers })
}
