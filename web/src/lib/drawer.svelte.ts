import type { Attachment } from 'svelte/attachments'

/**
 * A column that can be pinned beside the page, or tucked away to a strip at the edge. Tucked away, it slides in over
 * the page when the pointer rests on the strip (or it's tapped), and away again once the pointer has left, so what's
 * beside it never moves. Pinned or not is remembered per browser.
 */
export class Drawer {
  pinned = $state(true)
  /** Slid in, while it isn't pinned. */
  open = $state(false)
  #key: string
  #timer: ReturnType<typeof setTimeout> | undefined
  #column: HTMLElement | null = null
  #strip: HTMLElement | null = null

  constructor(key: string) {
    this.#key = key
    try {
      this.pinned = localStorage.getItem(key) !== '0'
    } catch {
      // storage unavailable: pinned
    }
  }

  setPinned(pinned: boolean): void {
    this.pinned = pinned
    // Unpinning leaves it slid in under the pointer: it goes when the pointer does.
    this.open = !pinned
    this.#after(null)
    try {
      localStorage.setItem(this.#key, pinned ? '1' : '0')
    } catch {
      // storage unavailable: just for this visit
    }
  }

  show(): void {
    this.#after(null)
    if (!this.pinned) this.open = true
  }

  hide(): void {
    this.#after(null)
    this.open = false
  }

  #after(ms: number | null, action?: () => void): void {
    clearTimeout(this.#timer)
    this.#timer = ms === null ? undefined : setTimeout(() => action?.(), ms)
  }

  /** Away in a moment, unless something in it is being typed in or picked from. */
  #leave(): void {
    if (this.pinned) return
    this.#after(400, () => {
      if (!this.#busy()) this.open = false
    })
  }

  #busy(): boolean {
    const active = document.activeElement
    return (
      active instanceof HTMLElement &&
      !!this.#column?.contains(active) &&
      active.matches('select, textarea, input:not([type=checkbox], [type=radio], [type=range], [type=button])')
    )
  }

  /** The strip shown while it's tucked away. */
  readonly strip: Attachment<HTMLElement> = (node) => {
    this.#strip = node
    // Only a mouse rests on things; a finger taps, which is a click.
    const enter = (e: PointerEvent) => {
      if (e.pointerType === 'mouse' && !e.buttons) this.#after(150, () => this.show())
    }
    const leave = (e: PointerEvent) => {
      if (e.pointerType === 'mouse') this.#leave()
    }
    node.addEventListener('pointerenter', enter)
    node.addEventListener('pointerleave', leave)
    return () => {
      node.removeEventListener('pointerenter', enter)
      node.removeEventListener('pointerleave', leave)
      this.#strip = null
    }
  }

  /** The column itself. */
  readonly column: Attachment<HTMLElement> = (node) => {
    this.#column = node
    const enter = () => {
      if (this.open) this.#after(null)
    }
    const leave = (e: PointerEvent) => {
      if (e.pointerType === 'mouse') this.#leave()
    }
    // A press elsewhere puts it away at once, also while something in it has the focus.
    const press = (e: PointerEvent) => {
      const target = e.target as Node
      if (this.open && !node.contains(target) && !this.#strip?.contains(target)) this.hide()
    }
    const key = (e: KeyboardEvent) => {
      if (e.key === 'Escape' && this.open) this.hide()
    }
    node.addEventListener('pointerenter', enter)
    node.addEventListener('pointerleave', leave)
    document.addEventListener('pointerdown', press, true)
    document.addEventListener('keydown', key)
    return () => {
      node.removeEventListener('pointerenter', enter)
      node.removeEventListener('pointerleave', leave)
      document.removeEventListener('pointerdown', press, true)
      document.removeEventListener('keydown', key)
      this.#after(null)
      this.#column = null
    }
  }
}
