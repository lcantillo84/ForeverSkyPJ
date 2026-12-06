import { useEffect, useState } from 'react'
import { loadImage } from '../lib/pictures'
import { loadDesignFonts, photoPath, sunstonePhotos, type ReadyPost } from '../lib/postDesigns'

export type Loaded = { logo: HTMLImageElement | null; photos: Record<string, HTMLImageElement | null> }

export function useLoaded() {
  const [loaded, setLoaded] = useState<Loaded | null>(null)
  useEffect(() => {
    let live = true
    Promise.all([loadDesignFonts(), loadImage('/brand/logo-full.png'), ...sunstonePhotos.map((n) => loadImage(photoPath(n)))])
      .then(([, logo, ...photos]) => { if (live) setLoaded({ logo: logo ?? null, photos: Object.fromEntries(sunstonePhotos.map((n, i) => [n, photos[i] ?? null])) }) })
      .catch(() => { if (live) setLoaded({ logo: null, photos: {} }) })
    return () => { live = false }
  }, [])
  return loaded
}

export const imagesFor = (post: ReadyPost, loaded: Loaded) => ({ photo: post.photo ? loaded.photos[post.photo] ?? null : null, logo: loaded.logo })
