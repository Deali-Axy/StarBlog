export function photoThumbnail(id: string, width = 600, quality?: number) {
  return `/api/v1/photos/${encodeURIComponent(id)}/thumbnail?width=${width}${quality ? `&quality=${quality}` : ""}`
}

export function photoThumbnailSet(id: string) {
  return [320, 480, 640, 800, 1200, 1600, 2000].map((width) => `${photoThumbnail(id, width)} ${width}w`).join(", ")
}

export function photoWallThumbnail(id: string, originalWidth: number) {
  const maxWidth = originalWidth > 0 ? Math.min(originalWidth, 1200) : 1200
  const widths = [320, 480, 640, 800].filter((width) => width < maxWidth)
  widths.push(maxWidth)
  return {
    src: photoThumbnail(id, Math.min(480, maxWidth), 72),
    srcSet: widths.map((width) => `${photoThumbnail(id, width, 72)} ${width}w`).join(", "),
  }
}

export function photoOriginal(filePath: string) {
  return `/media/photography/${filePath.replaceAll("\\", "/").replace(/^\/+/, "")}`
}
