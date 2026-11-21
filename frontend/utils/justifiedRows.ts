export interface JustifiedLayoutSource {
  mainFile?: {
    width?: number
    height?: number
    aspectRatio?: number
  }
}

export interface JustifiedLayoutOptions {
  containerWidth: number
  targetRowHeight: number
  maxRowHeight: number
  gap: number
  minAspectRatio?: number
  maxAspectRatio?: number
  lastRowFillThreshold?: number
}

export interface JustifiedRowItem<T> {
  item: T
  aspectRatio: number
  width: number
  height: number
}

export interface JustifiedRow<T> {
  items: JustifiedRowItem<T>[]
  height: number
  width: number
  isLast: boolean
}

interface PendingRowItem<T> {
  item: T
  aspectRatio: number
}

const defaultMinAspectRatio = 0.35
const defaultMaxAspectRatio = 4
const defaultLastRowFillThreshold = 0.72

export function getJustifiedAspectRatio(item: JustifiedLayoutSource, min = defaultMinAspectRatio, max = defaultMaxAspectRatio) {
  const file = item.mainFile
  const rawRatio = file?.aspectRatio || (
    file?.width && file?.height
      ? file.width / file.height
      : 1
  )

  if (!Number.isFinite(rawRatio) || rawRatio <= 0) {
    return 1
  }

  return Math.min(max, Math.max(min, rawRatio))
}

export function buildJustifiedRows<T extends JustifiedLayoutSource>(items: T[], options: JustifiedLayoutOptions): JustifiedRow<T>[] {
  const containerWidth = Math.floor(options.containerWidth)
  if (!items.length || containerWidth <= 0) return []

  const gap = Math.max(0, options.gap)
  const targetRowHeight = Math.max(64, options.targetRowHeight)
  const maxRowHeight = Math.max(targetRowHeight, options.maxRowHeight)
  const minAspectRatio = options.minAspectRatio ?? defaultMinAspectRatio
  const maxAspectRatio = options.maxAspectRatio ?? defaultMaxAspectRatio
  const lastRowFillThreshold = options.lastRowFillThreshold ?? defaultLastRowFillThreshold
  const rows: JustifiedRow<T>[] = []

  let pending: PendingRowItem<T>[] = []
  let aspectRatioSum = 0

  const availableWidth = (rowItems: PendingRowItem<T>[]) => Math.max(1, containerWidth - gap * Math.max(0, rowItems.length - 1))
  const exactHeightFor = (rowItems: PendingRowItem<T>[], ratioSum: number) => availableWidth(rowItems) / Math.max(ratioSum, minAspectRatio)

  const finalizeRow = (rowItems: PendingRowItem<T>[], ratioSum: number, isLast: boolean) => {
    if (!rowItems.length) return

    const exactHeight = exactHeightFor(rowItems, ratioSum)
    const widthAtTarget = ratioSum * targetRowHeight + gap * Math.max(0, rowItems.length - 1)
    const shouldFillRow = !isLast || widthAtTarget >= containerWidth * lastRowFillThreshold

    let rowHeight = shouldFillRow
      ? exactHeight
      : targetRowHeight

    if (rowHeight > maxRowHeight) {
      rowHeight = shouldFillRow && !isLast ? exactHeight : maxRowHeight
    }

    if (rowHeight * ratioSum + gap * Math.max(0, rowItems.length - 1) > containerWidth) {
      rowHeight = exactHeight
    }

    rowHeight = Math.max(1, Math.round(rowHeight))

    let usedWidth = 0
    const rowAvailableWidth = availableWidth(rowItems)
    const sizedItems = rowItems.map((entry, index) => {
      const isFinalFilledItem = shouldFillRow && index === rowItems.length - 1
      const width = isFinalFilledItem
        ? Math.max(1, rowAvailableWidth - usedWidth)
        : Math.max(1, Math.round(entry.aspectRatio * rowHeight))

      usedWidth += width

      return {
        ...entry,
        width,
        height: rowHeight,
      }
    })

    const rowWidth = sizedItems.reduce((sum, entry) => sum + entry.width, 0) + gap * Math.max(0, sizedItems.length - 1)

    rows.push({
      items: sizedItems,
      height: rowHeight,
      width: rowWidth,
      isLast,
    })
  }

  for (const item of items) {
    const entry = {
      item,
      aspectRatio: getJustifiedAspectRatio(item, minAspectRatio, maxAspectRatio),
    }

    if (!pending.length) {
      pending = [entry]
      aspectRatioSum = entry.aspectRatio
      continue
    }

    const currentHeight = exactHeightFor(pending, aspectRatioSum)
    const nextItems = [...pending, entry]
    const nextAspectRatioSum = aspectRatioSum + entry.aspectRatio
    const nextHeight = exactHeightFor(nextItems, nextAspectRatioSum)
    const currentIsCloser = Math.abs(currentHeight - targetRowHeight) < Math.abs(nextHeight - targetRowHeight)

    if (nextHeight <= targetRowHeight && pending.length > 1 && currentIsCloser && currentHeight <= maxRowHeight) {
      finalizeRow(pending, aspectRatioSum, false)
      pending = [entry]
      aspectRatioSum = entry.aspectRatio
      continue
    }

    pending = nextItems
    aspectRatioSum = nextAspectRatioSum

    if (nextHeight <= targetRowHeight) {
      finalizeRow(pending, aspectRatioSum, false)
      pending = []
      aspectRatioSum = 0
    }
  }

  finalizeRow(pending, aspectRatioSum, true)

  return rows
}
