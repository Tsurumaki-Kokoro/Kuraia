<template>
  <UModal
    v-model:open="open"
    fullscreen
    :title="t('quickView.title')"
    :description="t('quickView.description')"
    :close="false"
    :ui="{ content: 'p-0 overflow-hidden bg-black ring-0' }"
  >
    <template #content>
      <div class="quick-view-shell" :class="!panelOpen ? 'quick-view-shell-full' : ''">
        <main class="quick-view-stage">
          <div class="quick-view-topbar">
            <div class="flex min-w-0 items-center gap-2">
              <button type="button" class="quick-view-action" :aria-label="t('quickView.closeViewer')" :title="t('common.close')" @click="open = false">
                <UIcon name="i-heroicons-x-mark" class="h-5 w-5" />
              </button>
              <p class="hidden truncate text-sm font-medium text-white/80 md:block">
                {{ currentTitle }}
              </p>
            </div>

            <div class="flex items-center gap-1">
              <div class="mr-1 hidden items-center gap-0.5 rounded-full bg-white/10 px-1.5 py-0.5 sm:flex">
                <button
                  type="button"
                  class="quick-view-action h-7 w-7"
                  :disabled="!activeFile"
                  :aria-label="t('quickView.zoomOut')"
                  :title="t('quickView.zoomOut')"
                  @click="adjustZoom(-0.25)"
                >
                  <UIcon name="i-heroicons-minus" class="h-4 w-4" />
                </button>
                <button
                  type="button"
                  class="px-1.5 font-mono text-[11px] font-semibold text-white/85 hover:text-white"
                  :disabled="!activeFile"
                  :title="t('quickView.resetZoom')"
                  @click="resetZoom"
                >
                  {{ Math.round(zoomScale * 100) }}%
                </button>
                <button
                  type="button"
                  class="quick-view-action h-7 w-7"
                  :disabled="!activeFile"
                  :aria-label="t('quickView.zoomIn')"
                  :title="t('quickView.zoomIn')"
                  @click="adjustZoom(0.25)"
                >
                  <UIcon name="i-heroicons-plus" class="h-4 w-4" />
                </button>
              </div>

              <button
                type="button"
                class="quick-view-action"
                :class="current?.isFavorite ? 'quick-view-action-on' : ''"
                :disabled="!current || actionBusy"
                :aria-label="t('quickView.favorite')"
                :title="t('quickView.favorite')"
                @click="toggleFavorite"
              >
                <UIcon :name="current?.isFavorite ? 'i-heroicons-star-solid' : 'i-heroicons-star'" class="h-5 w-5" />
              </button>
              <button
                type="button"
                class="quick-view-action"
                :disabled="!activeFile"
                :aria-label="t('quickView.copyPath')"
                :title="t('quickView.copyPath')"
                @click="copyPath"
              >
                <UIcon name="i-heroicons-clipboard-document" class="h-5 w-5" />
              </button>
              <NuxtLink
                v-if="current"
                :to="`/illustrations/${current.id}`"
                class="quick-view-action"
                :aria-label="t('quickView.openDetail')"
                :title="t('quickView.openDetail')"
                @click="open = false"
              >
                <UIcon name="i-heroicons-arrow-top-right-on-square" class="h-5 w-5" />
              </NuxtLink>
              <button
                type="button"
                class="quick-view-action"
                :class="panelOpen ? 'quick-view-action-on' : ''"
                :aria-label="panelOpen ? t('quickView.hideInfo') : t('quickView.showInfo')"
                :aria-pressed="panelOpen"
                :title="panelOpen ? t('quickView.hideInfo') : t('quickView.showInfo')"
                @click="panelOpen = !panelOpen"
              >
                <UIcon name="i-heroicons-information-circle" class="h-5 w-5" />
              </button>
              <button
                type="button"
                class="quick-view-action quick-view-action-danger"
                :disabled="!current || actionBusy"
                :aria-label="t('quickView.moveToTrash')"
                :title="t('quickView.moveToTrash')"
                @click="confirmTrashOpen = true"
              >
                <UIcon name="i-heroicons-trash" class="h-5 w-5" />
              </button>
            </div>
          </div>

          <div
            class="quick-view-canvas select-none"
            :class="zoomScale > 1 ? (isDragging ? 'cursor-grabbing' : 'cursor-grab') : 'cursor-zoom-in'"
            @wheel.prevent="onWheelZoom"
            @pointerdown="onPointerDown"
            @pointermove="onPointerMove"
            @pointerup="onPointerUp"
            @pointercancel="onPointerUp"
            @dblclick="toggleDoubleClickZoom"
          >
            <USkeleton v-if="pending" class="h-[70vh] w-[min(70vw,48rem)] rounded-lg bg-white/10" />
            <template v-else-if="activeFile && !fullImageError">
              <USkeleton
                v-if="!fullImageLoaded"
                class="pointer-events-none absolute h-[65vh] w-[min(68vw,44rem)] rounded-lg bg-white/10"
              />
              <img
                :key="activeFile.id"
                :src="`/api/images/${activeFile.id}/full`"
                :alt="currentTitle"
                draggable="false"
                class="quick-view-image transition-opacity duration-150"
                :class="fullImageLoaded ? 'opacity-100' : 'opacity-0'"
                :style="imageTransformStyle"
                @load="fullImageLoaded = true"
                @error="fullImageError = true"
              >
            </template>
            <div v-else class="flex flex-col items-center gap-3 text-white/60">
              <UIcon :name="fullImageError ? 'i-heroicons-exclamation-triangle' : 'i-heroicons-photo'" class="h-16 w-16" />
              <p class="text-sm">{{ fullImageError ? t('gallery.tile.unavailable') : t('quickView.noImage') }}</p>
            </div>
          </div>

          <div v-if="current && current.files.length > 1" class="quick-view-thumbstrip">
            <button
              v-for="(file, fileIdx) in current.files"
              :key="file.id"
              type="button"
              class="quick-view-thumb"
              :class="activeFileIndex === fileIdx ? 'quick-view-thumb-on' : ''"
              :title="file.fileName"
              @click="selectFile(fileIdx)"
            >
              <img :src="`/api/images/${file.id}/thumbnail`" :alt="file.fileName" class="h-full w-full object-cover">
            </button>
          </div>

          <button
            v-if="hasPrev"
            type="button"
            class="quick-view-nav quick-view-nav-left"
            :aria-label="t('quickView.prevImage')"
            @click="prev"
          >
            <UIcon name="i-heroicons-chevron-left" class="h-6 w-6" />
          </button>
          <button
            v-if="hasNext"
            type="button"
            class="quick-view-nav quick-view-nav-right"
            :aria-label="t('quickView.nextImage')"
            @click="next"
          >
            <UIcon name="i-heroicons-chevron-right" class="h-6 w-6" />
          </button>

          <div class="quick-view-counter flex items-center gap-2">
            <span v-if="itemIds.length > 1">{{ internalIndex + 1 }} / {{ itemIds.length }}</span>
            <span class="hidden text-white/55 md:inline">{{ t('quickView.shortcutsHint') }}</span>
          </div>
        </main>

        <aside v-if="panelOpen" class="quick-view-info">
          <div class="flex items-start justify-between gap-3 px-5 py-4" style="border-bottom: 1px solid var(--app-border);">
            <div class="min-w-0">
              <p class="section-label mb-1">{{ t('quickView.infoTitle') }}</p>
              <h2 class="line-clamp-2 text-[15px] font-semibold leading-snug" style="color: var(--app-ink);">
                {{ currentTitle }}
              </h2>
            </div>
            <button type="button" class="tool-button h-8 w-8 justify-center p-0 lg:hidden" :aria-label="t('quickView.closeInfo')" @click="panelOpen = false">
              <UIcon name="i-heroicons-x-mark" class="h-4 w-4" />
            </button>
          </div>

          <div class="flat-scroll min-h-0 flex-1 space-y-5 overflow-y-auto px-5 py-4">
            <section>
              <p class="section-label mb-2">{{ t('quickView.details') }}</p>
              <div v-if="pending" class="space-y-2">
                <USkeleton class="h-5 w-36" />
                <USkeleton class="h-5 w-52" />
                <USkeleton class="h-5 w-44" />
              </div>
              <div v-else class="space-y-2 text-[13px]" style="color: var(--app-ink-2);">
                <p v-if="current">{{ t('quickView.created', { date: formatDate(current.createdAt) }) }}</p>
                <p v-if="current">{{ t('quickView.updated', { date: formatDate(current.updatedAt) }) }}</p>
                <p v-if="current?.rating">
                  <UBadge :label="t(`gallery.ratings.${current.rating}`)" color="info" variant="soft" size="xs" />
                </p>
                <p v-if="activeFile">{{ activeFile.width }} x {{ activeFile.height }} px</p>
                <p v-if="activeFile">{{ formatFileSize(activeFile.fileSizeBytes) }} · {{ activeFile.fileExtension }}</p>
                <p v-if="activeFile?.isMissing" class="font-medium text-danger">{{ t('quickView.missingFile') }}</p>
                <p v-if="activeFile" class="break-all font-mono text-[11px]" style="color: var(--app-muted);">{{ activeFile.filePath }}</p>
              </div>
            </section>

            <section>
              <div class="mb-2 flex flex-wrap items-center justify-between gap-2">
                <div class="flex items-center gap-1.5">
                  <p class="section-label">{{ t('quickView.tags') }}</p>
                  <button
                    type="button"
                    class="inline-flex cursor-pointer items-center gap-1 rounded px-1.5 py-0.5 text-[11px] font-medium transition hover:opacity-80"
                    style="background: color-mix(in srgb, var(--app-accent) 12%, transparent); color: var(--app-accent);"
                    :disabled="!current || actionBusy"
                    :title="t('detail.autoTag')"
                    @click="runSingleAutoTag"
                  >
                    <UIcon name="i-heroicons-sparkles" class="h-3 w-3" />
                    <span>{{ t('detail.autoTag') }}</span>
                  </button>
                </div>
                <USelectMenu
                  v-model="tagIdsToAdd"
                  :items="availableTagOptions"
                  value-key="value"
                  multiple
                  :search-input="{ placeholder: t('quickView.searchTags') }"
                  :placeholder="t('quickView.addTags')"
                  class="w-full sm:w-40"
                  :disabled="!availableTagOptions.length || actionBusy"
                />
              </div>
              <div v-if="current?.tags.length" class="mb-2.5 flex flex-wrap items-center justify-between gap-1.5">
                <CommonTagSourceSwitcher :counts="tagCountsBySource" compact />
                <button
                  v-if="!allSourcesVisible"
                  type="button"
                  class="text-[11px] font-medium hover:underline"
                  style="color: var(--app-accent);"
                  @click="showAllSources"
                >
                  {{ t('tagSources.showAll') }}
                </button>
              </div>
              <div v-if="groupedTags.length" class="space-y-3">
                <div
                  v-for="group in groupedTags"
                  :key="group.source"
                  class="space-y-1.5"
                >
                  <div class="flex items-center gap-1 text-[10px] font-semibold uppercase tracking-wider" style="color: var(--app-muted);">
                    <UIcon :name="TAG_SOURCE_META[group.source].icon" class="h-3 w-3" />
                    <span>{{ t(`tagSources.${group.source}Full`) }}</span>
                    <span class="font-mono">({{ group.tags.length }})</span>
                  </div>
                  <div class="flex flex-wrap gap-1.5">
                    <span
                      v-for="tag in group.tags"
                      :key="tag.id"
                      class="quick-meta-chip"
                      :class="`tag-chip-${group.source}`"
                    >
                      <button
                        type="button"
                        class="cursor-pointer hover:underline"
                        :title="t('quickView.filterByTag')"
                        @click="filterByTag(tag.id)"
                      >
                        {{ formatQuickTagLabel(tag) }}
                      </button>
                      <button
                        type="button"
                        class="inline-flex cursor-pointer items-center opacity-60 hover:opacity-100"
                        :aria-label="t('quickView.removeTag')"
                        :title="t('quickView.removeTag')"
                        @click="removeTag(tag.id)"
                      >
                        <UIcon name="i-heroicons-x-mark" class="h-3 w-3" />
                      </button>
                    </span>
                  </div>
                </div>
              </div>
              <div
                v-else-if="!pending && current?.tags.length"
                class="flex flex-wrap items-center justify-between gap-2 rounded-lg border px-2.5 py-2 text-xs"
                style="border-color: var(--app-border); background: var(--app-surface-sub); color: var(--app-muted);"
              >
                <span>{{ t('tagSources.hiddenNotice', { count: current.tags.length }) }}</span>
                <button type="button" class="font-semibold hover:underline" style="color: var(--app-accent);" @click="showAllSources">
                  {{ t('tagSources.showAll') }}
                </button>
              </div>
              <p v-else-if="!pending" class="text-sm text-muted-token">{{ t('quickView.noTags') }}</p>
              <UButton
                v-if="tagIdsToAdd.length"
                :label="t('quickView.addSelectedTags')"
                color="neutral"
                variant="outline"
                size="sm"
                class="mt-3"
                :loading="actionBusy"
                @click="addSelectedTags"
              />
            </section>

            <section>
              <div class="mb-2 flex flex-wrap items-center justify-between gap-2">
                <p class="section-label">{{ t('quickView.authors') }}</p>
                <USelectMenu
                  v-model="authorIdsToAdd"
                  :items="availableAuthorOptions"
                  value-key="value"
                  multiple
                  :search-input="{ placeholder: t('quickView.searchAuthors') }"
                  :placeholder="t('quickView.addAuthors')"
                  class="w-full sm:w-44"
                  :disabled="!availableAuthorOptions.length || actionBusy"
                />
              </div>
              <div class="flex flex-wrap gap-1.5">
                <button
                  v-for="author in current?.authors ?? []"
                  :key="author.id"
                  type="button"
                  class="quick-meta-chip"
                  @click="removeAuthor(author.id)"
                >
                  <img
                    v-if="author.avatarPath && !brokenAvatars[author.id]"
                    :src="`/api/authors/${author.id}/avatar`"
                    :alt="author.name"
                    class="h-4 w-4 rounded-full object-cover"
                    @error="brokenAvatars[author.id] = true"
                  >
                  <span>{{ author.name }}</span>
                  <UIcon name="i-heroicons-x-mark" class="h-3 w-3 opacity-60" />
                </button>
                <p v-if="!pending && !(current?.authors.length)" class="text-sm text-muted-token">{{ t('quickView.noAuthors') }}</p>
              </div>
              <UButton
                v-if="authorIdsToAdd.length"
                :label="t('quickView.addSelectedAuthors')"
                color="neutral"
                variant="outline"
                size="sm"
                class="mt-3"
                :loading="actionBusy"
                @click="addSelectedAuthors"
              />
            </section>

            <section>
              <div class="mb-2 flex items-center justify-between gap-2">
                <p class="section-label">{{ t('detail.pixivTitle') }}</p>
                <button
                  type="button"
                  class="inline-flex cursor-pointer items-center gap-1 rounded px-1.5 py-0.5 text-[11px] font-medium transition hover:opacity-80"
                  style="background: color-mix(in srgb, var(--app-accent) 12%, transparent); color: var(--app-accent);"
                  :disabled="!current || actionBusy"
                  @click="runSinglePixivSync"
                >
                  <UIcon name="i-heroicons-cloud-arrow-down" class="h-3 w-3" />
                  <span>{{ t('detail.pixivSyncBtn') }}</span>
                </button>
              </div>

              <div v-if="pixivSource" class="mb-2 flex flex-wrap items-center gap-2 text-xs">
                <UBadge
                  :label="t(`gallery.pixivStatuses.${pixivSource.syncStatus}`)"
                  :color="pixivSource.syncStatus === 'synced' ? 'success' : (pixivSource.syncStatus === 'failed' ? 'error' : 'neutral')"
                  variant="soft"
                  size="xs"
                />
                <a
                  v-if="pixivSource.sourceUrl"
                  :href="pixivSource.sourceUrl"
                  target="_blank"
                  rel="noopener noreferrer"
                  class="inline-flex items-center gap-1 font-mono hover:underline"
                  style="color: var(--app-accent);"
                >
                  <span>pixiv:{{ pixivSource.externalId }}</span>
                  <UIcon name="i-heroicons-arrow-top-right-on-square" class="h-3 w-3" />
                </a>
              </div>

              <div v-if="(current?.relatedPages?.length ?? 0) > 1" class="mt-2 space-y-1.5">
                <p class="text-[11px]" style="color: var(--app-muted);">
                  {{ t('detail.pixivRelatedPages', { count: current?.relatedPages?.length ?? 0 }) }}
                </p>
                <div class="flex flex-wrap gap-1.5">
                  <NuxtLink
                    v-for="rel in current?.relatedPages ?? []"
                    :key="rel.illustrationId"
                    :to="`/illustrations/${rel.illustrationId}`"
                    class="overflow-hidden rounded border-2 transition"
                    :style="rel.isCurrent ? 'border-color: var(--app-accent);' : 'border-color: var(--app-border);'"
                    @click="open = false"
                  >
                    <img
                      v-if="rel.mainFileId"
                      :src="`/api/images/${rel.mainFileId}/thumbnail`"
                      :alt="rel.fileName || 'page'"
                      class="h-11 w-11 object-cover"
                    >
                  </NuxtLink>
                </div>
              </div>
            </section>
          </div>
        </aside>
      </div>
    </template>
  </UModal>

  <UModal
    v-model:open="confirmTrashOpen"
    :title="t('quickView.trashModalTitle')"
    :description="t('quickView.trashModalDesc')"
  >
    <template #body>
      <p class="text-sm text-muted-token">
        {{ t('quickView.trashModalBody') }}
      </p>
    </template>
    <template #footer>
      <div class="flex justify-end gap-2">
        <UButton :label="t('common.cancel')" color="neutral" variant="outline" @click="() => { confirmTrashOpen = false }" />
        <UButton :label="t('quickView.trashButton')" color="error" :loading="actionBusy" @click="trashCurrent" />
      </div>
    </template>
  </UModal>
</template>

<script setup lang="ts">
import type { IllustrationDetailDto } from '~/types/api'
import { TAG_SOURCE_META } from '~/composables/useTagDisplayPrefs'
import { formatDate, formatFileSize } from '~/utils/format'
import { formatTagDisplayName } from '~/utils/tagDisplay'

type SelectOption = {
  label: string
  value: string
}

const props = defineProps<{
  itemIds: string[]
  currentIndex: number
  tagOptions: SelectOption[]
  authorOptions: SelectOption[]
}>()

const emit = defineEmits<{
  navigate: [index: number]
  changed: []
  trashed: [id: string]
  filterTag: [tagId: string]
}>()

const open = defineModel<boolean>('open', { default: false })
const { t, locale } = useI18n()
const { get, put, post, del } = useApi()
const toast = useToast()
const brokenAvatars = reactive<Record<string, boolean>>({})

const internalIndex = ref(props.currentIndex)
const activeFileIndex = ref(0)
const zoomScale = ref(1)
const panX = ref(0)
const panY = ref(0)
const isDragging = ref(false)
let dragStartX = 0
let dragStartY = 0
let dragOriginX = 0
let dragOriginY = 0

const current = ref<IllustrationDetailDto | null>(null)
const pending = ref(false)
const actionBusy = ref(false)
const panelOpen = ref(false)
const confirmTrashOpen = ref(false)
const tagIdsToAdd = ref<string[]>([])
const authorIdsToAdd = ref<string[]>([])
const fullImageLoaded = ref(false)
const fullImageError = ref(false)

const currentId = computed(() => props.itemIds[internalIndex.value])
const activeFile = computed(() => current.value?.files[activeFileIndex.value] ?? current.value?.files[0])

watch(() => activeFile.value?.id, () => {
  fullImageLoaded.value = false
  fullImageError.value = false
})
const currentTitle = computed(() => current.value?.title || activeFile.value?.fileName || t('quickView.untitled'))
const imageTransformStyle = computed(() => ({
  transform: `translate(${panX.value}px, ${panY.value}px) scale(${zoomScale.value})`,
}))
const hasPrev = computed(() => internalIndex.value > 0)
const hasNext = computed(() => internalIndex.value < props.itemIds.length - 1)

const availableTagOptions = computed(() => {
  const assigned = new Set((current.value?.tags ?? []).map(tag => tag.id))
  return props.tagOptions.filter(tag => !assigned.has(tag.value))
})

const availableAuthorOptions = computed(() => {
  const assigned = new Set((current.value?.authors ?? []).map(author => author.id))
  return props.authorOptions.filter(author => !assigned.has(author.value))
})

watch(() => props.currentIndex, (value) => {
  internalIndex.value = value
})

watch(open, (value) => {
  if (value) {
    internalIndex.value = props.currentIndex
    panelOpen.value = false
    loadCurrent()
  }
})

watch(currentId, () => {
  if (open.value) loadCurrent()
})

async function loadCurrent() {
  if (!currentId.value) return

  pending.value = true
  activeFileIndex.value = 0
  resetZoom()
  tagIdsToAdd.value = []
  authorIdsToAdd.value = []
  try {
    current.value = await get<IllustrationDetailDto>(`/api/illustrations/${currentId.value}`)
    // Preload additional files for multi-file illustrations
    if (current.value?.files.length > 1) {
      for (const file of current.value.files.slice(1, 5)) {
        const img = new Image()
        img.src = `/api/images/${file.id}/full`
      }
    }
  } finally {
    pending.value = false
  }
}

function selectFile(index: number) {
  activeFileIndex.value = index
  resetZoom()
}

function adjustZoom(delta: number) {
  const next = Math.min(5, Math.max(0.5, Number((zoomScale.value + delta).toFixed(2))))
  zoomScale.value = next
  if (next <= 1) {
    panX.value = 0
    panY.value = 0
  }
}

function resetZoom() {
  zoomScale.value = 1
  panX.value = 0
  panY.value = 0
}

function toggleDoubleClickZoom() {
  if (zoomScale.value > 1) {
    resetZoom()
  } else {
    zoomScale.value = 2
  }
}

function onWheelZoom(e: WheelEvent) {
  if (!activeFile.value) return
  adjustZoom(e.deltaY < 0 ? 0.2 : -0.2)
}

function onPointerDown(e: PointerEvent) {
  if (zoomScale.value <= 1) return
  isDragging.value = true
  dragStartX = e.clientX
  dragStartY = e.clientY
  dragOriginX = panX.value
  dragOriginY = panY.value
  ;(e.currentTarget as HTMLElement)?.setPointerCapture?.(e.pointerId)
}

function onPointerMove(e: PointerEvent) {
  if (!isDragging.value) return
  panX.value = dragOriginX + (e.clientX - dragStartX)
  panY.value = dragOriginY + (e.clientY - dragStartY)
}

function onPointerUp() {
  isDragging.value = false
}

function prev() {
  if (!hasPrev.value) return
  internalIndex.value--
  emit('navigate', internalIndex.value)
}

function next() {
  if (!hasNext.value) return
  internalIndex.value++
  emit('navigate', internalIndex.value)
}

async function toggleFavorite() {
  if (!current.value) return
  actionBusy.value = true
  try {
    const nextValue = !current.value.isFavorite
    await put<IllustrationDetailDto>(`/api/illustrations/${current.value.id}`, { isFavorite: nextValue })
    current.value.isFavorite = nextValue
    emit('changed')
  } finally {
    actionBusy.value = false
  }
}

async function copyPath() {
  if (!activeFile.value) return
  try {
    await navigator.clipboard.writeText(activeFile.value.filePath)
    toast.add({ title: t('quickView.pathCopied'), color: 'success' })
  } catch {
    toast.add({ title: t('quickView.copyFailed'), color: 'warning' })
  }
}

const { refreshActiveJobs } = useActiveJobs()
const { allSourcesVisible, showAllSources, countTagsBySource, groupTagsBySource } = useTagDisplayPrefs()
const { prefs } = useUserPrefs()
const thresholdFilteredTags = computed(() =>
  (current.value?.tags ?? []).filter(tag =>
    tag.source !== 'ai' || typeof tag.confidence !== 'number' || tag.confidence >= prefs.value.minAiConfidence,
  ),
)
const tagCountsBySource = computed(() => countTagsBySource(current.value?.tags))
const groupedTags = computed(() => groupTagsBySource(thresholdFilteredTags.value))
const pixivSource = computed(() =>
  current.value?.externalSources?.find(s => s.platform === 'pixiv') ?? null,
)

function formatQuickTagLabel(tag: { name: string; category?: string; source?: string; confidence?: number; displayNamesJson?: string }) {
  const displayName = formatTagDisplayName(tag, locale.value, prefs.value.tagDisplayFormat)
  const base = tag.category ? `${displayName} · ${tag.category}` : displayName
  if (prefs.value.showAiConfidence && tag.source === 'ai' && typeof tag.confidence === 'number') {
    return `${base} (${Math.round(tag.confidence * 100)}%)`
  }
  return base
}

async function runSingleAutoTag() {
  if (!current.value) return
  actionBusy.value = true
  try {
    await post('/api/tagging/jobs', {
      illustrationIds: [current.value.id],
      forceRetag: true,
    })
    await refreshActiveJobs()
    toast.add({ title: t('detail.autoTagQueued'), color: 'success' })
  } finally {
    actionBusy.value = false
  }
}

async function runSinglePixivSync() {
  if (!current.value) return
  actionBusy.value = true
  try {
    await post('/api/pixiv/jobs', {
      illustrationIds: [current.value.id],
      forceResync: true,
    })
    await refreshActiveJobs()
    toast.add({ title: t('detail.pixivSyncQueued'), color: 'success' })
  } finally {
    actionBusy.value = false
  }
}

async function addSelectedTags() {
  if (!current.value || !tagIdsToAdd.value.length) return
  actionBusy.value = true
  try {
    await Promise.all(tagIdsToAdd.value.map(tagId =>
      post(`/api/illustrations/${current.value!.id}/tags`, { tagId }),
    ))
    await loadCurrent()
    emit('changed')
  } finally {
    actionBusy.value = false
  }
}

function filterByTag(tagId: string) {
  emit('filterTag', tagId)
  open.value = false
}

async function removeTag(tagId: string) {
  if (!current.value) return
  actionBusy.value = true
  try {
    await del(`/api/illustrations/${current.value.id}/tags/${tagId}`)
    await loadCurrent()
    emit('changed')
  } finally {
    actionBusy.value = false
  }
}

async function addSelectedAuthors() {
  if (!current.value || !authorIdsToAdd.value.length) return
  actionBusy.value = true
  try {
    await Promise.all(authorIdsToAdd.value.map(authorId =>
      post(`/api/illustrations/${current.value!.id}/authors`, { authorId }),
    ))
    await loadCurrent()
    emit('changed')
  } finally {
    actionBusy.value = false
  }
}

async function removeAuthor(authorId: string) {
  if (!current.value) return
  actionBusy.value = true
  try {
    await del(`/api/illustrations/${current.value.id}/authors/${authorId}`)
    await loadCurrent()
    emit('changed')
  } finally {
    actionBusy.value = false
  }
}

async function trashCurrent() {
  if (!current.value) return
  const trashedId = current.value.id
  actionBusy.value = true
  try {
    await del(`/api/illustrations/${trashedId}`)
    confirmTrashOpen.value = false
    open.value = false
    emit('trashed', trashedId)
    emit('changed')
    toast.add({ title: t('quickView.movedToTrash'), color: 'success' })
  } finally {
    actionBusy.value = false
  }
}

function onKeyDown(e: KeyboardEvent) {
  if (!open.value || confirmTrashOpen.value) return
  const target = e.target as HTMLElement | null
  if (target && (target.tagName === 'INPUT' || target.tagName === 'TEXTAREA' || target.isContentEditable)) {
    return
  }

  if (e.key === 'ArrowLeft') { e.preventDefault(); prev() }
  else if (e.key === 'ArrowRight') { e.preventDefault(); next() }
  else if (e.key === 'i' || e.key === 'I') { e.preventDefault(); panelOpen.value = !panelOpen.value }
  else if (e.key === 'f' || e.key === 'F') { e.preventDefault(); void toggleFavorite() }
  else if (e.key === '0') { e.preventDefault(); resetZoom() }
  else if (e.key === '=' || e.key === '+') { e.preventDefault(); adjustZoom(0.25) }
  else if (e.key === '-') { e.preventDefault(); adjustZoom(-0.25) }
  else if ((e.key === 'Delete' || e.key === 'Backspace') && current.value && !actionBusy.value) {
    e.preventDefault()
    confirmTrashOpen.value = true
  }
}

onMounted(() => window.addEventListener('keydown', onKeyDown))
onUnmounted(() => window.removeEventListener('keydown', onKeyDown))
</script>
