<template>
  <div v-if="pending" class="flat-page">
    <USkeleton class="h-40 rounded-lg" />
    <USkeleton class="h-[28rem] rounded-lg" />
    <USkeleton class="h-56 rounded-lg" />
  </div>

  <div v-else-if="!illustration" class="flat-page">
    <EmptyState
      icon="i-heroicons-exclamation-circle"
      :title="t('detail.notFoundTitle')"
      :description="t('detail.notFoundDesc')"
    >
      <template #actions>
        <UButton to="/illustrations" :label="t('detail.backToList')" color="primary" />
      </template>
    </EmptyState>
  </div>

  <div v-else class="flat-page">
    <PageHeader
      :title="illustration.title || t('detail.untitled')"
      :eyebrow="t('detail.eyebrow')"
      :description="t('detail.description')"
    >
      <template #actions>
        <UButton to="/illustrations" :label="t('common.back')" color="neutral" variant="outline" />
        <UButton
          :label="t('detail.autoTag')"
          icon="i-heroicons-sparkles"
          color="primary"
          variant="soft"
          :loading="autoTagging"
          @click="runAutoTag"
        />
        <UButton
          :label="t('detail.pixivSyncBtn')"
          icon="i-heroicons-cloud-arrow-down"
          color="info"
          variant="soft"
          :loading="pixivSyncing"
          @click="runPixivSync"
        />
        <UButton
          :label="illustration.isFavorite ? t('detail.favorited') : t('detail.favorite')"
          :icon="illustration.isFavorite ? 'i-heroicons-star-solid' : 'i-heroicons-star'"
          :color="illustration.isFavorite ? 'warning' : 'neutral'"
          :variant="illustration.isFavorite ? 'soft' : 'outline'"
          @click="toggleFavorite"
        />
      </template>
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="t('detail.createdMeta', { date: formatDateShort(illustration.createdAt) })" />
        <UBadge variant="soft" color="neutral" :label="t('detail.filesMeta', { count: illustration.files.length })" />
        <UBadge v-if="illustration.rating" variant="soft" color="info" :label="t(`gallery.ratings.${illustration.rating}`)" />
        <UBadge v-if="illustration.isDeleted" variant="soft" color="error" :label="t('detail.deletedBadge')" />
      </template>
    </PageHeader>

    <div class="grid gap-4 xl:grid-cols-[1.4fr_0.6fr]">
      <Panel :title="t('detail.preview')" :eyebrow="t('detail.imageEyebrow')">
        <div class="space-y-3">
          <button
            type="button"
            class="image-tile relative flex max-h-[80vh] min-h-[16rem] w-full cursor-zoom-in items-center justify-center overflow-hidden rounded-lg border md:min-h-[28rem]"
            style="border-color: var(--app-border);"
            @click="zoomOpen = true"
          >
            <USkeleton
              v-if="activeFile && !fullImageLoaded && !fullImageError"
              class="absolute inset-4 rounded-lg"
            />
            <img
              v-if="activeFile && !fullImageError"
              :key="activeFile.id"
              :src="`/api/images/${activeFile.id}/full`"
              :alt="illustration.title || 'illustration'"
              class="max-h-[72vh] max-w-full object-contain transition-opacity duration-200"
              :class="fullImageLoaded ? 'opacity-100' : 'opacity-0'"
              @load="fullImageLoaded = true"
              @error="fullImageError = true"
            >
            <div v-else class="flex flex-col items-center gap-2" style="color: var(--app-muted);">
              <UIcon :name="fullImageError ? 'i-heroicons-exclamation-triangle' : 'i-heroicons-photo'" class="h-14 w-14 opacity-60" />
              <span v-if="fullImageError" class="text-xs font-medium">{{ t('gallery.tile.unavailable') }}</span>
            </div>
          </button>

          <div v-if="illustration.files.length > 1" class="grid grid-cols-4 gap-3 lg:grid-cols-6">
            <button
              v-for="(file, idx) in illustration.files"
              :key="file.id"
              type="button"
              class="overflow-hidden rounded-lg border-2 transition"
              :style="activeFileIndex === idx ? 'border-color: var(--app-accent);' : 'border-color: var(--app-border);'"
              @click="activeFileIndex = idx"
            >
              <img :src="`/api/images/${file.id}/thumbnail`" :alt="file.fileName" class="aspect-square w-full object-cover">
            </button>
          </div>
        </div>
      </Panel>

      <Panel :title="t('detail.metadata')" :eyebrow="t('detail.editEyebrow')">
        <div class="space-y-4">
          <UFormField :label="t('detail.titleLabel')">
            <UInput v-model="editForm.title" :placeholder="t('detail.titlePlaceholder')" />
          </UFormField>

          <UFormField :label="t('detail.descLabel')">
            <UTextarea v-model="editForm.description" :rows="5" :placeholder="t('detail.descPlaceholder')" />
          </UFormField>

          <div class="grid gap-3 md:grid-cols-2">
            <div class="surface-inset px-4 py-3">
              <p class="section-label">{{ t('detail.createdLabel') }}</p>
              <p class="mt-1 text-sm" style="color: var(--app-ink-2);">{{ formatDate(illustration.createdAt) }}</p>
            </div>
            <div class="surface-inset px-4 py-3">
              <p class="section-label">{{ t('detail.updatedLabel') }}</p>
              <p class="mt-1 text-sm" style="color: var(--app-ink-2);">{{ formatDate(illustration.updatedAt) }}</p>
            </div>
          </div>

          <div class="flex flex-wrap gap-2">
            <UButton :label="t('detail.saveMetadata')" color="primary" :loading="savingMetadata" :disabled="!metadataDirty" @click="saveMetadata" />
            <UButton :label="t('detail.reset')" color="neutral" variant="outline" :disabled="!metadataDirty" @click="resetMetadata" />
            <UButton
              v-if="!illustration.isDeleted"
              :label="t('detail.moveToTrash')"
              color="error"
              variant="outline"
              :loading="deleting"
              @click="softDelete"
            />
            <UButton
              v-else
              :label="t('common.restore')"
              color="primary"
              variant="outline"
              :loading="deleting"
              @click="restore"
            />
          </div>
        </div>
      </Panel>
    </div>

    <div class="grid gap-4 xl:grid-cols-2">
      <Panel :title="t('detail.tagsTitle')" :eyebrow="t('detail.tagsEyebrow')" :description="t('detail.tagsDesc')">
        <template #actions>
          <USelectMenu
            v-model="tagToAdd"
            :items="availableTags"
            value-key="value"
            :placeholder="tagOptionsPending ? t('detail.loadingTags') : t('detail.addTag')"
            :search-input="{ placeholder: t('quickView.searchTags') }"
            :disabled="tagOptionsPending"
          />
        </template>

        <div class="space-y-3">
          <div v-if="illustration.tags.length" class="flex flex-wrap items-center justify-between gap-2 border-b pb-2.5" style="border-color: var(--app-border);">
            <CommonTagSourceSwitcher :counts="tagCountsBySource" compact />
            <button
              v-if="!allSourcesVisible"
              type="button"
              class="text-xs font-medium hover:underline"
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
              <div class="flex items-center gap-1.5 text-[11px] font-semibold uppercase tracking-wider" style="color: var(--app-muted);">
                <UIcon :name="TAG_SOURCE_META[group.source].icon" class="h-3.5 w-3.5" />
                <span>{{ t(`tagSources.${group.source}Full`) }}</span>
                <span class="font-mono text-[10px]">({{ group.tags.length }})</span>
              </div>
              <div class="flex flex-wrap gap-1.5">
                <span
                  v-for="tag in group.tags"
                  :key="tag.id"
                  class="inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs font-medium"
                  :class="`tag-chip-${group.source}`"
                >
                  <NuxtLink
                    :to="{ path: '/illustrations', query: { tagIds: [tag.id] } }"
                    class="hover:underline"
                    :title="t('quickView.filterByTag')"
                  >
                    {{ formatTagChipLabel(tag) }}
                  </NuxtLink>
                  <button
                    type="button"
                    class="inline-flex cursor-pointer items-center rounded-full p-0.5 opacity-70 hover:opacity-100"
                    :aria-label="t('quickView.removeTag')"
                    :title="t('quickView.removeTag')"
                    @click="removeTag(tag.id)"
                  >
                    <UIcon name="i-heroicons-x-mark" class="h-3 w-3" aria-hidden="true" />
                  </button>
                </span>
              </div>
            </div>
          </div>

          <div
            v-else-if="illustration.tags.length"
            class="flex flex-wrap items-center justify-between gap-2 rounded-lg border px-3 py-2 text-xs"
            style="border-color: var(--app-border); background: var(--app-surface-sub); color: var(--app-muted);"
          >
            <span>{{ t('tagSources.hiddenNotice', { count: illustration.tags.length }) }}</span>
            <button type="button" class="font-semibold hover:underline" style="color: var(--app-accent);" @click="showAllSources">
              {{ t('tagSources.showAll') }}
            </button>
          </div>
          <span v-else class="text-sm" style="color: var(--app-muted);">{{ t('detail.noTags') }}</span>
        </div>
      </Panel>

      <Panel :title="t('detail.authorsTitle')" :eyebrow="t('detail.authorsEyebrow')" :description="t('detail.authorsDesc')">
        <template #actions>
          <USelectMenu
            v-model="authorToAdd"
            :items="availableAuthors"
            value-key="value"
            :placeholder="authorOptionsPending ? t('detail.loadingAuthors') : t('detail.addAuthor')"
            :search-input="{ placeholder: t('quickView.searchAuthors') }"
            :disabled="authorOptionsPending"
          />
        </template>

        <div class="flex flex-wrap gap-2">
          <span
            v-for="author in illustration.authors"
            :key="author.id"
            class="inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs font-medium"
            style="border-color: var(--app-border); background: var(--app-surface-sub); color: var(--app-ink);"
          >
            <img
              v-if="author.avatarPath && !brokenAvatars[author.id]"
              :src="`/api/authors/${author.id}/avatar`"
              :alt="author.name"
              class="h-4 w-4 rounded-full object-cover"
              @error="brokenAvatars[author.id] = true"
            >
            <span>{{ author.name }}</span>
            <button
              type="button"
              class="inline-flex cursor-pointer items-center rounded-full p-0.5 opacity-60 hover:opacity-100"
              :aria-label="t('common.delete')"
              :title="t('common.delete')"
              @click="removeAuthor(author.id)"
            >
              <UIcon name="i-heroicons-x-mark" class="h-3 w-3" aria-hidden="true" />
            </button>
          </span>
          <span v-if="!illustration.authors.length" class="text-sm" style="color: var(--app-muted);">{{ t('detail.noAuthors') }}</span>
        </div>
      </Panel>
    </div>

    <Panel :title="t('detail.pixivTitle')" :eyebrow="t('detail.pixivEyebrow')" :description="t('detail.pixivDesc')">
      <template #actions>
        <div class="flex items-center gap-2">
          <UBadge
            v-if="pixivSource"
            :label="t(`gallery.pixivStatuses.${pixivSource.syncStatus}`)"
            :color="pixivSource.syncStatus === 'synced' ? 'success' : (pixivSource.syncStatus === 'failed' ? 'error' : 'neutral')"
            variant="soft"
          />
          <a
            v-if="pixivSource?.sourceUrl"
            :href="pixivSource.sourceUrl"
            target="_blank"
            rel="noopener noreferrer"
            class="inline-flex items-center gap-1 text-xs font-medium hover:underline"
            style="color: var(--app-accent);"
          >
            <span>pixiv:{{ pixivSource.externalId }}</span>
            <UIcon name="i-heroicons-arrow-top-right-on-square" class="h-3.5 w-3.5" />
          </a>
        </div>
      </template>

      <div class="space-y-4">
        <div v-if="pixivSource && pixivSource.syncStatus === 'synced'" class="space-y-3">
          <div class="grid gap-3 md:grid-cols-4">
            <div class="surface-inset px-3.5 py-2.5">
              <p class="section-label">{{ t('detail.pixivOriginalTitle') }}</p>
              <p class="mt-1 truncate text-sm font-medium" style="color: var(--app-ink);">{{ pixivSource.originalTitle || '—' }}</p>
            </div>
            <div class="surface-inset px-3.5 py-2.5">
              <p class="section-label">{{ t('detail.pixivPublishedAt') }}</p>
              <p class="mt-1 text-sm" style="color: var(--app-ink-2);">{{ pixivSource.publishedAt ? formatDate(pixivSource.publishedAt) : '—' }}</p>
            </div>
            <div class="surface-inset px-3.5 py-2.5">
              <p class="section-label">{{ t('detail.pixivPageIndex') }}</p>
              <p class="mt-1 font-mono text-sm" style="color: var(--app-ink-2);">{{ pixivSource.pageIndex !== undefined && pixivSource.pageIndex !== null ? `p${pixivSource.pageIndex}` : '—' }}</p>
            </div>
            <div class="surface-inset px-3.5 py-2.5">
              <p class="section-label">{{ t('detail.pixivRestrict') }}</p>
              <p class="mt-1 text-sm" style="color: var(--app-ink-2);">
                {{ pixivSource.xRestrict === 2 ? 'R-18G' : (pixivSource.xRestrict === 1 ? 'R-18' : t('detail.pixivAllAges')) }}
              </p>
            </div>
          </div>

          <div
            v-if="pixivPlainCaption"
            class="surface-inset px-4 py-3 text-xs whitespace-pre-wrap leading-relaxed"
            style="color: var(--app-ink-2);"
          >
            {{ pixivPlainCaption }}
          </div>
        </div>

        <div class="flex flex-wrap items-end gap-2">
          <UFormField :label="t('detail.pixivBindLabel')" class="w-full min-w-0 flex-1 sm:min-w-[16rem]">
            <UInput
              v-model="pixivBindInput"
              :placeholder="t('detail.pixivBindPlaceholder')"
              @keyup.enter="bindPixivPid"
            />
          </UFormField>
          <UButton
            :label="t('detail.pixivBindBtn')"
            icon="i-heroicons-link"
            color="neutral"
            variant="outline"
            :loading="pixivBinding"
            :disabled="!pixivBindInput.trim()"
            @click="bindPixivPid"
          />
        </div>

        <div v-if="(illustration.relatedPages?.length ?? 0) > 1" class="space-y-2">
          <p class="section-label">{{ t('detail.pixivRelatedPages', { count: illustration.relatedPages?.length ?? 0 }) }}</p>
          <div class="grid grid-cols-3 gap-2.5 sm:grid-cols-5 md:grid-cols-8">
            <NuxtLink
              v-for="rel in illustration.relatedPages"
              :key="rel.illustrationId"
              :to="`/illustrations/${rel.illustrationId}`"
              class="group overflow-hidden rounded-lg border-2 transition"
              :style="rel.isCurrent ? 'border-color: var(--app-accent);' : 'border-color: var(--app-border);'"
            >
              <img
                v-if="rel.mainFileId"
                :src="`/api/images/${rel.mainFileId}/thumbnail`"
                :alt="rel.fileName || rel.title || 'page'"
                class="aspect-square w-full object-cover"
              >
              <div class="px-1.5 py-1 text-center font-mono text-[10px]" style="color: var(--app-muted);">
                {{ rel.pageIndex !== undefined && rel.pageIndex !== null ? `p${rel.pageIndex}` : (rel.isCurrent ? 'current' : 'page') }}
              </div>
            </NuxtLink>
          </div>
        </div>
      </div>
    </Panel>

    <Panel :title="t('detail.filesTitle')" :eyebrow="t('detail.filesEyebrow')" :description="t('detail.filesDesc')">
      <div class="overflow-x-auto">
        <UTable :data="fileRows" :columns="fileCols" />
      </div>
    </Panel>

    <Panel
      v-if="illustration.isDeleted"
      :title="t('detail.dangerTitle')"
      :eyebrow="t('detail.dangerEyebrow')"
      :description="t('detail.dangerDesc')"
    >
      <UButton :label="t('detail.deletePermanently')" color="error" @click="() => { deletePhysicalFiles = false; showHardDeleteConfirm = true }" />
    </Panel>

    <UModal v-model:open="zoomOpen" :ui="{ content: 'max-w-[92vw] max-h-[92vh] p-0 bg-transparent shadow-none ring-0' }">
      <template #content>
        <div class="relative flex items-center justify-center">
          <button
            type="button"
            class="quick-view-action absolute right-2 top-2 z-10 bg-black/60"
            :aria-label="t('detail.closePreview')"
            @click="zoomOpen = false"
          >
            <UIcon name="i-heroicons-x-mark" class="h-5 w-5" />
          </button>
          <img
            v-if="activeFile"
            :src="`/api/images/${activeFile.id}/full`"
            :alt="illustration.title || 'illustration'"
            class="max-h-[92vh] max-w-[92vw] rounded-lg object-contain"
          >
        </div>
      </template>
    </UModal>

    <UModal v-model:open="showHardDeleteConfirm" :title="t('detail.hardDeleteTitle')">
      <template #body>
        <p class="text-sm" style="color: var(--app-muted);">
          {{ t('detail.hardDeleteDesc') }}
        </p>
        <div
          class="mt-3 space-y-1.5 rounded-lg border p-3"
          style="border-color: var(--app-border); background: var(--app-surface-sub);"
        >
          <UCheckbox v-model="deletePhysicalFiles" :label="t('detail.deletePhysicalOption')" />
          <p
            class="text-xs"
            :class="deletePhysicalFiles ? 'font-semibold' : ''"
            :style="deletePhysicalFiles ? 'color: var(--app-danger);' : 'color: var(--app-muted);'"
          >
            {{ deletePhysicalFiles ? t('detail.deletePhysicalWarning') : t('detail.deletePhysicalHint') }}
          </p>
        </div>
      </template>
      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton :label="t('common.cancel')" color="neutral" variant="outline" @click="() => { showHardDeleteConfirm = false }" />
          <UButton :label="t('detail.deletePermanently')" color="error" :loading="deleting" @click="hardDelete" />
        </div>
      </template>
    </UModal>
  </div>
</template>

<script setup lang="ts">
import type { BindPixivResultDto, HardDeleteIllustrationSummaryDto, IllustrationDetailDto, TagListItemDto, AuthorListItemDto, PagedResult } from '~/types/api'
import { TAG_SOURCE_META } from '~/composables/useTagDisplayPrefs'
import { formatDate, formatDateShort, formatFileSize } from '~/utils/format'
import { formatTagDisplayName, stripHtmlCaption } from '~/utils/tagDisplay'

const route = useRoute()
const router = useRouter()
const { t, locale } = useI18n()
const { get, put, post, del } = useApi()
const toast = useToast()

const id = route.params.id as string
const zoomOpen = ref(false)
const showHardDeleteConfirm = ref(false)
const fullImageLoaded = ref(false)
const fullImageError = ref(false)
const deletePhysicalFiles = ref(false)
const editForm = reactive({ title: '', description: '' })
const allTags = ref<TagListItemDto[]>([])
const allAuthors = ref<AuthorListItemDto[]>([])
const tagOptionsPending = ref(true)
const authorOptionsPending = ref(true)
const tagToAdd = ref<string>()
const authorToAdd = ref<string>()

const { data: illustration, pending, refresh } = useLazyFetch<IllustrationDetailDto>(
  computed(() => `/api/illustrations/${id}`),
  {
    query: computed(() => ({ includeDeleted: route.query.includeDeleted === 'true' ? 'true' : undefined })),
  },
)

const assignablePageSize = 100

async function fetchAllPagedItems<T>(url: string): Promise<T[]> {
  const firstPage = await get<PagedResult<T>>(url, {
    page: 1,
    pageSize: assignablePageSize,
    sortBy: 'name',
    sortDirection: 'asc',
  })

  if (firstPage.totalPages <= 1) {
    return firstPage.items
  }

  const remainingPages = await Promise.all(
    Array.from({ length: firstPage.totalPages - 1 }, (_, index) =>
      get<PagedResult<T>>(url, {
        page: index + 2,
        pageSize: assignablePageSize,
        sortBy: 'name',
        sortDirection: 'asc',
      }),
    ),
  )

  return [firstPage, ...remainingPages].flatMap(page => page.items)
}

async function loadAssignableTags() {
  tagOptionsPending.value = true
  try {
    allTags.value = await fetchAllPagedItems<TagListItemDto>('/api/tags')
  } finally {
    tagOptionsPending.value = false
  }
}

async function loadAssignableAuthors() {
  authorOptionsPending.value = true
  try {
    allAuthors.value = await fetchAllPagedItems<AuthorListItemDto>('/api/authors')
  } finally {
    authorOptionsPending.value = false
  }
}

void Promise.all([loadAssignableTags(), loadAssignableAuthors()]).catch(() => {})

const activeFileIndex = ref(0)

watch(illustration, value => {
  if (!value) return
  activeFileIndex.value = 0
  editForm.title = value.title || ''
  editForm.description = value.description || ''
}, { immediate: true })

const activeFile = computed(() => illustration.value?.files?.[activeFileIndex.value] || illustration.value?.files?.[0] || illustration.value?.mainFile)

watch(() => activeFile.value?.id, () => {
  fullImageLoaded.value = false
  fullImageError.value = false
})

const metadataDirty = computed(() =>
  Boolean(illustration.value) && (
    editForm.title !== (illustration.value?.title || '')
    || editForm.description !== (illustration.value?.description || '')
  ),
)

const availableTags = computed(() =>
  allTags.value
    .filter(tag => !illustration.value?.tags.some(existing => existing.id === tag.id))
    .map(tag => {
      const displayName = formatTagDisplayName(tag, locale.value)
      return {
        label: tag.category ? `${displayName} · ${tag.category}` : displayName,
        value: tag.id,
      }
    }),
)

const availableAuthors = computed(() =>
  allAuthors.value
    .filter(author => !illustration.value?.authors.some(existing => existing.id === author.id))
    .map(author => ({ label: author.name, value: author.id })),
)

const fileCols = computed(() => [
  { accessorKey: 'fileName', header: t('detail.fileCols.file') },
  { accessorKey: 'path', header: t('detail.fileCols.path') },
  { accessorKey: 'size', header: t('detail.fileCols.size') },
  { accessorKey: 'dimensions', header: t('detail.fileCols.dimensions') },
  { accessorKey: 'status', header: t('detail.fileCols.status') },
])

const fileRows = computed(() => (illustration.value?.files ?? []).map(file => ({
  fileName: file.fileName,
  path: file.filePath,
  size: formatFileSize(file.fileSizeBytes),
  dimensions: `${file.width} × ${file.height}`,
  status: file.isMissing ? t('detail.missingStatus') : file.fileExtension,
})))

const savingMetadata = ref(false)
const deleting = ref(false)

async function saveMetadata() {
  if (!metadataDirty.value) return
  savingMetadata.value = true
  try {
    await put(`/api/illustrations/${id}`, {
      title: editForm.title || '',
      description: editForm.description || '',
    })
    toast.add({ title: t('detail.metadataUpdated'), color: 'success' })
    refresh()
  } finally {
    savingMetadata.value = false
  }
}

function resetMetadata() {
  if (!illustration.value) return
  editForm.title = illustration.value.title || ''
  editForm.description = illustration.value.description || ''
}

async function toggleFavorite() {
  if (!illustration.value) return
  await put(`/api/illustrations/${id}`, { isFavorite: !illustration.value.isFavorite })
  illustration.value.isFavorite = !illustration.value.isFavorite
}

const autoTagging = ref(false)
const pixivSyncing = ref(false)
const pixivBinding = ref(false)
const pixivBindInput = ref('')
const brokenAvatars = reactive<Record<string, boolean>>({})
const { refreshActiveJobs } = useActiveJobs()
const { allSourcesVisible, showAllSources, countTagsBySource, groupTagsBySource } = useTagDisplayPrefs()
const { prefs } = useUserPrefs()

const thresholdFilteredTags = computed(() =>
  (illustration.value?.tags ?? []).filter(tag =>
    tag.source !== 'ai' || typeof tag.confidence !== 'number' || tag.confidence >= prefs.value.minAiConfidence,
  ),
)
const tagCountsBySource = computed(() => countTagsBySource(illustration.value?.tags))
const groupedTags = computed(() => groupTagsBySource(thresholdFilteredTags.value))

const pixivSource = computed(() =>
  illustration.value?.externalSources?.find(s => s.platform === 'pixiv') ?? null,
)
const pixivPlainCaption = computed(() => stripHtmlCaption(pixivSource.value?.originalCaption))

watch(pixivSource, (src) => {
  if (src?.externalId && !pixivBindInput.value) {
    pixivBindInput.value = src.externalId
  }
}, { immediate: true })

function formatTagChipLabel(tag: { name: string; category?: string; source?: string; confidence?: number; displayNamesJson?: string }) {
  const displayName = formatTagDisplayName(tag, locale.value, prefs.value.tagDisplayFormat)
  const base = tag.category ? `${displayName} · ${tag.category}` : displayName
  if (prefs.value.showAiConfidence && tag.source === 'ai' && typeof tag.confidence === 'number') {
    return `${base} (${Math.round(tag.confidence * 100)}%)`
  }
  return base
}

async function runAutoTag() {
  autoTagging.value = true
  try {
    await post('/api/tagging/jobs', {
      illustrationIds: [id],
      forceRetag: true,
    })
    await refreshActiveJobs()
    toast.add({ title: t('detail.autoTagQueued'), color: 'success' })
  } finally {
    autoTagging.value = false
  }
}

async function runPixivSync() {
  pixivSyncing.value = true
  try {
    await post('/api/pixiv/jobs', {
      illustrationIds: [id],
      forceResync: true,
    })
    await refreshActiveJobs()
    toast.add({ title: t('detail.pixivSyncQueued'), color: 'success' })
  } finally {
    pixivSyncing.value = false
  }
}

async function bindPixivPid() {
  if (!pixivBindInput.value.trim()) return
  pixivBinding.value = true
  try {
    const res = await post<BindPixivResultDto>(`/api/pixiv/illustrations/${id}/bind`, {
      pidOrUrl: pixivBindInput.value.trim(),
      syncNow: true,
    })
    illustration.value = res.illustration
    toast.add({
      title: res.synced ? t('detail.pixivBindSyncedToast') : t('detail.pixivBindSavedToast'),
      description: res.message || undefined,
      color: res.synced ? 'success' : 'warning',
    })
  } finally {
    pixivBinding.value = false
  }
}

watch(tagToAdd, async (tagId) => {
  if (!tagId) return
  await addTag(tagId)
  tagToAdd.value = undefined
})

watch(authorToAdd, async (authorId) => {
  if (!authorId) return
  await addAuthor(authorId)
  authorToAdd.value = undefined
})

async function addTag(tagId: string) {
  await post(`/api/illustrations/${id}/tags`, { tagId })
  refresh()
}

async function removeTag(tagId: string) {
  await del(`/api/illustrations/${id}/tags/${tagId}`)
  refresh()
}

async function addAuthor(authorId: string) {
  await post(`/api/illustrations/${id}/authors`, { authorId })
  refresh()
}

async function removeAuthor(authorId: string) {
  await del(`/api/illustrations/${id}/authors/${authorId}`)
  refresh()
}

async function softDelete() {
  deleting.value = true
  try {
    await del(`/api/illustrations/${id}`)
    toast.add({ title: t('detail.trashedToast'), color: 'success' })
    router.push('/illustrations')
  } finally {
    deleting.value = false
  }
}

async function restore() {
  deleting.value = true
  try {
    await post(`/api/illustrations/${id}/restore`)
    toast.add({ title: t('detail.restoredToast'), color: 'success' })
    refresh()
  } finally {
    deleting.value = false
  }
}

async function hardDelete() {
  deleting.value = true
  try {
    const summary = await del<HardDeleteIllustrationSummaryDto>(
      `/api/illustrations/${id}/permanent?deletePhysicalFiles=${deletePhysicalFiles.value}`,
    )
    const parts: string[] = []
    if (summary.physicalFilesDeleted > 0) {
      parts.push(t('trash.physicalDeletedSummary', { count: summary.physicalFilesDeleted }))
    }
    if (summary.physicalFilesSkippedReadOnly > 0 || summary.physicalFilesFailed > 0) {
      parts.push(t('trash.physicalSkippedWarning', {
        readonly: summary.physicalFilesSkippedReadOnly,
        failed: summary.physicalFilesFailed,
      }))
    }
    toast.add({
      title: t('detail.hardDeletedToast'),
      description: parts.length > 0 ? parts.join(' ') : undefined,
      color: summary.physicalFilesFailed > 0 || summary.physicalFilesSkippedReadOnly > 0 ? 'warning' : 'success',
    })
    router.push('/trash')
  } finally {
    deleting.value = false
  }
}
</script>
