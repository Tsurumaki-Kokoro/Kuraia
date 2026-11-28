<template>
  <article
    class="group relative overflow-hidden rounded-lg border bg-white transition"
    :class="selected ? 'ring-2 ring-stone-950' : 'hover:-translate-y-px hover:shadow-sm'"
    :style="selected ? 'border-color: var(--app-ink);' : 'border-color: var(--app-border);'"
  >
    <button
      type="button"
      class="block w-full text-left"
      @click="$emit('select', illustration)"
    >
      <div class="image-tile relative overflow-hidden" :class="compact ? 'aspect-square' : 'aspect-[4/5]'">
        <img
          v-if="illustration.mainFile"
          :src="`/api/images/${illustration.mainFile.id}/thumbnail`"
          :alt="illustration.title || illustration.mainFile.fileName"
          class="h-full w-full object-cover transition duration-200 group-hover:scale-[1.015]"
          loading="lazy"
        />
        <div v-else class="flex h-full items-center justify-center">
          <UIcon name="i-heroicons-photo" class="h-10 w-10 text-neutral-300" />
        </div>

        <div
          v-if="illustration.mainFile?.isMissing"
          class="absolute bottom-2 left-2 rounded px-1.5 py-0.5 text-[10px] font-semibold uppercase"
          style="background: var(--app-danger); color: #fff;"
        >
          Missing
        </div>
      </div>

      <div class="space-y-2 p-3">
        <div class="min-w-0">
          <p class="truncate text-[13px] font-semibold" style="color: var(--app-ink);">
            {{ illustration.title || illustration.mainFile?.fileName || '(untitled)' }}
          </p>
          <p class="mt-0.5 truncate font-mono text-[11px]" style="color: var(--app-muted);">
            {{ fileMeta }}
          </p>
        </div>

        <div v-if="!compact" class="flex min-h-5 flex-wrap gap-1">
          <span
            v-for="tag in visibleTags.slice(0, 3)"
            :key="tag.id"
            class="inline-flex items-center gap-1 rounded border px-1.5 py-0.5 text-[11px] font-medium"
            :class="`tag-chip-${normalizeTagSource(tag.source)}`"
          >
            <UIcon :name="TAG_SOURCE_META[normalizeTagSource(tag.source)].icon" class="h-3 w-3 shrink-0" />
            <span>{{ formatTagDisplayName(tag, locale, prefs.tagDisplayFormat) }}</span>
          </span>
          <span
            v-if="visibleTags.length > 3"
            class="inline-flex items-center px-1 text-[11px]"
            style="color: var(--app-muted);"
          >
            +{{ visibleTags.length - 3 }}
          </span>
        </div>
      </div>
    </button>

    <div class="pointer-events-none absolute inset-x-0 top-0 z-10 flex items-start justify-between gap-2 p-2">
      <button
        v-if="selectable"
        type="button"
        class="pointer-events-auto flex h-7 w-7 items-center justify-center rounded-md border bg-white/90 shadow-sm backdrop-blur"
        :style="selected ? 'border-color: var(--app-ink); color: var(--app-ink);' : 'border-color: rgba(255,255,255,0.55); color: var(--app-muted);'"
        :aria-pressed="selected"
        aria-label="Toggle selection"
        @click="$emit('toggleSelect', illustration)"
      >
        <UIcon :name="selected ? 'i-heroicons-check' : 'i-heroicons-plus'" class="h-4 w-4" />
      </button>
      <span v-else />

      <button
        type="button"
        class="pointer-events-auto flex h-7 w-7 items-center justify-center rounded-md border bg-white/90 shadow-sm backdrop-blur transition hover:bg-white"
        :style="illustration.isFavorite ? 'border-color: rgba(217,119,6,0.35); color: #b45309;' : 'border-color: rgba(255,255,255,0.55); color: var(--app-muted);'"
        :aria-pressed="illustration.isFavorite"
        aria-label="Toggle favorite"
        @click="$emit('toggleFavorite')"
      >
        <UIcon :name="illustration.isFavorite ? 'i-heroicons-star-solid' : 'i-heroicons-star'" class="h-4 w-4" />
      </button>
    </div>
  </article>
</template>

<script setup lang="ts">
import type { IllustrationListItemDto } from '~/types/api'
import { TAG_SOURCE_META, normalizeTagSource } from '~/composables/useTagDisplayPrefs'
import { formatFileSize } from '~/utils/format'
import { formatTagDisplayName } from '~/utils/tagDisplay'

const { locale } = useI18n()
const { filterVisibleTags } = useTagDisplayPrefs()
const { prefs } = useUserPrefs()

const props = defineProps<{
  illustration: IllustrationListItemDto
  selected?: boolean
  selectable?: boolean
  compact?: boolean
}>()

const visibleTags = computed(() =>
  filterVisibleTags(props.illustration.tags).filter(tag =>
    tag.source !== 'ai' || typeof tag.confidence !== 'number' || tag.confidence >= prefs.value.minAiConfidence,
  ),
)

defineEmits<{
  select: [illustration: IllustrationListItemDto]
  toggleFavorite: []
  toggleSelect: [illustration: IllustrationListItemDto]
}>()

const fileMeta = computed(() => {
  const file = props.illustration.mainFile
  if (!file) return 'No file'
  return `${file.width}x${file.height} · ${formatFileSize(file.fileSizeBytes)}`
})
</script>
