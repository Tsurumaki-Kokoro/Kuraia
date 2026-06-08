<template>
  <UModal
    v-model:open="open"
    :ui="{ content: 'max-w-6xl p-0 overflow-hidden' }"
    :close="{ color: 'neutral', variant: 'ghost' }"
  >
    <template #content>
      <div v-if="current" class="grid max-h-[88vh] min-h-[540px] grid-cols-1 overflow-hidden bg-white lg:grid-cols-[minmax(0,1fr)_320px]">
        <div class="relative flex min-h-[420px] items-center justify-center bg-neutral-950">
          <img
            v-if="current.mainFile"
            :key="current.id"
            :src="`/api/images/${current.mainFile.id}/full`"
            :alt="current.title || current.mainFile.fileName"
            class="h-full w-full object-contain"
          />
          <div v-else class="flex flex-col items-center gap-3">
            <UIcon name="i-heroicons-photo" class="h-16 w-16 text-neutral-700" />
            <p class="text-sm text-neutral-500">No image available</p>
          </div>

          <button
            v-if="hasPrev"
            type="button"
            class="absolute left-3 top-1/2 flex h-9 w-9 -translate-y-1/2 items-center justify-center rounded-md bg-white/10 text-white backdrop-blur transition hover:bg-white/20"
            aria-label="Previous"
            @click="prev"
          >
            <UIcon name="i-heroicons-chevron-left" class="h-5 w-5" />
          </button>
          <button
            v-if="hasNext"
            type="button"
            class="absolute right-3 top-1/2 flex h-9 w-9 -translate-y-1/2 items-center justify-center rounded-md bg-white/10 text-white backdrop-blur transition hover:bg-white/20"
            aria-label="Next"
            @click="next"
          >
            <UIcon name="i-heroicons-chevron-right" class="h-5 w-5" />
          </button>

          <div
            v-if="items.length > 1"
            class="absolute bottom-3 left-1/2 -translate-x-1/2 rounded px-2 py-1 text-[11px] font-medium tabular-nums"
            style="background: rgba(0,0,0,0.58); color: rgba(255,255,255,0.88);"
          >
            {{ internalIndex + 1 }} / {{ items.length }}
          </div>
        </div>

        <aside class="flat-scroll flex min-h-0 flex-col overflow-y-auto" style="border-left: 1px solid var(--app-border);">
          <div class="space-y-3 p-4" style="border-bottom: 1px solid var(--app-border);">
            <div class="flex items-start justify-between gap-3">
              <div class="min-w-0">
                <p class="flat-kicker mb-1">Quick view</p>
                <h2 class="text-[15px] font-semibold leading-snug" style="color: var(--app-ink); text-wrap: pretty;">
                  {{ current.title || current.mainFile?.fileName || '(untitled)' }}
                </h2>
              </div>
              <button
                type="button"
                class="tool-button h-8 w-8 justify-center p-0"
                :class="{ 'tool-button-on': current.isFavorite }"
                aria-label="Toggle favorite"
                @click="$emit('toggleFavorite', current)"
              >
                <UIcon :name="current.isFavorite ? 'i-heroicons-star-solid' : 'i-heroicons-star'" class="h-4 w-4" />
              </button>
            </div>

            <div class="grid grid-cols-2 gap-2">
              <UButton :to="`/illustrations/${current.id}`" label="Open detail" icon="i-heroicons-arrow-top-right-on-square" color="neutral" variant="outline" block @click="open = false" />
              <UButton label="Move trash" icon="i-heroicons-trash" color="error" variant="outline" block @click="$emit('trash', current)" />
            </div>
          </div>

          <div class="space-y-5 p-4">
            <p v-if="current.description" class="text-sm leading-relaxed" style="color: var(--app-muted); text-wrap: pretty;">
              {{ current.description }}
            </p>

            <section>
              <p class="flat-kicker mb-2">Details</p>
              <div class="space-y-1.5 text-[12px]" style="color: var(--app-muted);">
                <p>Added {{ formatDateShort(current.createdAt) }}</p>
                <p v-if="current.mainFile">{{ current.mainFile.width }} x {{ current.mainFile.height }} px</p>
                <p v-if="current.mainFile">{{ formatFileSize(current.mainFile.fileSizeBytes) }} · {{ current.mainFile.fileExtension }}</p>
                <p v-if="current.mainFile?.isMissing" style="color: var(--app-danger);">Physical file is missing</p>
              </div>
            </section>

            <section>
              <p class="flat-kicker mb-2">Tags</p>
              <div v-if="current.tags.length" class="flex flex-wrap gap-1">
                <span
                  v-for="tag in current.tags"
                  :key="tag.id"
                  class="rounded border px-1.5 py-0.5 text-[11px] font-medium"
                  style="border-color: var(--app-border); background: var(--app-surface-sub); color: var(--app-ink-2);"
                >
                  {{ tag.category ? `${tag.name} · ${tag.category}` : tag.name }}
                </span>
              </div>
              <p v-else class="text-sm" style="color: var(--app-muted);">No tags assigned.</p>
            </section>

            <section>
              <p class="flat-kicker mb-2">Authors</p>
              <div v-if="current.authors.length" class="space-y-1">
                <p v-for="author in current.authors" :key="author.id" class="text-[13px]" style="color: var(--app-ink-2);">
                  {{ author.name }}
                </p>
              </div>
              <p v-else class="text-sm" style="color: var(--app-muted);">No authors linked.</p>
            </section>
          </div>

          <div class="mt-auto flex items-center justify-between px-4 py-3" style="border-top: 1px solid var(--app-border);">
            <button type="button" class="tool-button" :disabled="!hasPrev" @click="prev">
              <UIcon name="i-heroicons-chevron-left" class="h-4 w-4" /> Prev
            </button>
            <span class="font-mono text-[11px]" style="color: var(--app-faint);">left / right</span>
            <button type="button" class="tool-button" :disabled="!hasNext" @click="next">
              Next <UIcon name="i-heroicons-chevron-right" class="h-4 w-4" />
            </button>
          </div>
        </aside>
      </div>
    </template>
  </UModal>
</template>

<script setup lang="ts">
import type { IllustrationListItemDto } from '~/types/api'
import { formatDateShort, formatFileSize } from '~/utils/format'

const props = defineProps<{
  items: IllustrationListItemDto[]
  currentIndex: number
}>()

const emit = defineEmits<{
  navigate: [index: number]
  toggleFavorite: [illustration: IllustrationListItemDto]
  trash: [illustration: IllustrationListItemDto]
}>()

const open = defineModel<boolean>('open', { default: false })
const internalIndex = ref(props.currentIndex)

watch(() => props.currentIndex, (val) => {
  internalIndex.value = val
})

watch(open, (value) => {
  if (value) internalIndex.value = props.currentIndex
})

const current = computed(() => props.items[internalIndex.value] ?? null)
const hasPrev = computed(() => internalIndex.value > 0)
const hasNext = computed(() => internalIndex.value < props.items.length - 1)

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

function onKeyDown(e: KeyboardEvent) {
  if (!open.value) return
  if (e.key === 'ArrowLeft') { e.preventDefault(); prev() }
  if (e.key === 'ArrowRight') { e.preventDefault(); next() }
}

onMounted(() => window.addEventListener('keydown', onKeyDown))
onUnmounted(() => window.removeEventListener('keydown', onKeyDown))
</script>
