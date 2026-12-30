const ACCEPTED_TYPES = ['image/png', 'image/jpeg']
const MAX_SOURCE_BYTES = 8 * 1024 * 1024
const OUTPUT_SIZE = 512

function loadImage(url: string): Promise<HTMLImageElement> {
  return new Promise((resolve, reject) => {
    const image = new Image()

    image.onload = () => resolve(image)
    image.onerror = () => reject(new Error('Could not read the image.'))
    image.src = url
  })
}

/**
 * Crops the image to a centred square and resizes it to 512×512 PNG in the
 * browser. The server stores that small PNG as the workspace logo, so every
 * Home Screen and notification icon comes from the same square source.
 */
export async function fileToSquarePngDataUrl(file: File): Promise<string> {
  if (!ACCEPTED_TYPES.includes(file.type) || file.size > MAX_SOURCE_BYTES) {
    throw new Error('Use a PNG or JPG image under 8 MB.')
  }

  const objectUrl = URL.createObjectURL(file)

  try {
    const image = await loadImage(objectUrl)
    const width = image.naturalWidth
    const height = image.naturalHeight

    if (!width || !height) {
      throw new Error('Could not read the image.')
    }

    const side = Math.min(width, height)
    const canvas = document.createElement('canvas')
    canvas.width = OUTPUT_SIZE
    canvas.height = OUTPUT_SIZE

    const context = canvas.getContext('2d')

    if (!context) {
      throw new Error('Could not read the image.')
    }

    context.imageSmoothingEnabled = true
    context.imageSmoothingQuality = 'high'
    context.drawImage(
      image,
      (width - side) / 2,
      (height - side) / 2,
      side,
      side,
      0,
      0,
      OUTPUT_SIZE,
      OUTPUT_SIZE,
    )

    return canvas.toDataURL('image/png')
  } finally {
    URL.revokeObjectURL(objectUrl)
  }
}
