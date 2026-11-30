import { useEffect, useRef, useState } from 'react'
import type { PointerEvent } from 'react'
import { Eraser } from 'lucide-react'

interface SignaturePadProps {
  onChange: (dataUrl: string | null) => void
  value?: string | null
  height?: number
  label?: string
}

/** Small pointer-driven canvas used for handover/e-signature capture. */
export function SignaturePad({ onChange, value, height = 140, label = 'Signature' }: SignaturePadProps) {
  const canvasRef = useRef<HTMLCanvasElement>(null)
  const drawingRef = useRef(false)
  const lastPointRef = useRef<{ x: number; y: number } | null>(null)
  const hasInkRef = useRef(false)
  const [dirty, setDirty] = useState(false)

  useEffect(() => {
    const canvas = canvasRef.current
    if (!canvas) return
    const ratio = window.devicePixelRatio || 1
    const width = canvas.clientWidth || 400
    canvas.width = Math.round(width * ratio)
    canvas.height = Math.round(height * ratio)
    const context = canvas.getContext('2d')
    if (!context) return
    context.scale(ratio, ratio)
    context.lineWidth = 2
    context.lineCap = 'round'
    context.lineJoin = 'round'
    context.strokeStyle = '#1e293b'
    context.fillStyle = '#ffffff'
    context.fillRect(0, 0, width, height)

    if (value && !dirty) {
      const image = new Image()
      image.onload = () => {
        context.drawImage(image, 0, 0, width, height)
        hasInkRef.current = true
      }
      image.src = value
    }
  }, [height, value, dirty])

  const pointFromEvent = (event: PointerEvent<HTMLCanvasElement>) => {
    const rect = event.currentTarget.getBoundingClientRect()
    return { x: event.clientX - rect.left, y: event.clientY - rect.top }
  }

  const handlePointerDown = (event: PointerEvent<HTMLCanvasElement>) => {
    const context = canvasRef.current?.getContext('2d')
    if (!context) return
    event.currentTarget.setPointerCapture(event.pointerId)
    drawingRef.current = true
    lastPointRef.current = pointFromEvent(event)
    const point = lastPointRef.current
    context.beginPath()
    context.moveTo(point.x, point.y)
  }

  const handlePointerMove = (event: PointerEvent<HTMLCanvasElement>) => {
    if (!drawingRef.current) return
    const context = canvasRef.current?.getContext('2d')
    if (!context || !lastPointRef.current) return
    const point = pointFromEvent(event)
    context.lineTo(point.x, point.y)
    context.stroke()
    lastPointRef.current = point
    hasInkRef.current = true
    setDirty(true)
  }

  const handlePointerUp = () => {
    if (!drawingRef.current) return
    drawingRef.current = false
    lastPointRef.current = null
    if (hasInkRef.current && canvasRef.current) {
      onChange(canvasRef.current.toDataURL('image/png'))
    }
  }

  const clear = () => {
    const canvas = canvasRef.current
    const context = canvas?.getContext('2d')
    if (!canvas || !context) return
    const ratio = window.devicePixelRatio || 1
    context.setTransform(1, 0, 0, 1, 0, 0)
    context.clearRect(0, 0, canvas.width, canvas.height)
    context.scale(ratio, ratio)
    context.fillStyle = '#ffffff'
    context.fillRect(0, 0, canvas.clientWidth, height)
    hasInkRef.current = false
    setDirty(true)
    onChange(null)
  }

  return (
    <div>
      <div className="mb-1.5 flex items-center justify-between">
        <span className="label-field mb-0">{label}</span>
        <button type="button" className="inline-flex items-center gap-1 text-xs font-medium text-brand-600 dark:text-brand-300 hover:underline" onClick={clear}>
          <Eraser className="h-3.5 w-3.5" /> Clear
        </button>
      </div>
      <canvas
        ref={canvasRef}
        style={{ height }}
        className="w-full cursor-crosshair touch-none rounded-lg border border-slate-300 dark:border-slate-600 bg-white dark:border-slate-600"
        onPointerDown={handlePointerDown}
        onPointerMove={handlePointerMove}
        onPointerUp={handlePointerUp}
        onPointerCancel={handlePointerUp}
        aria-label={label}
      />
    </div>
  )
}
