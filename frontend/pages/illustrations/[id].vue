<template>
  <div v-if="pending" class="flat-page">
    <USkeleton class="h-40 rounded-xl" />
    <USkeleton class="h-[28rem] rounded-xl" />
    <USkeleton class="h-56 rounded-xl" />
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
            class="image-tile flex max-h-[80vh] min-h-[28rem] w-full cursor-zoom-in items-center justify-center overflow-hidden rounded-lg border"
            style="border-color: var(--app-border);"
            @click="zoomOpen = true"
          >
            <img
              v-if="activeFile"
              :src="`/api/images/${activeFile.id}/full`"
              :alt="illustration.title || 'illustration'"
              class="max-h-[72vh] max-w-full object-contain"
            >
            <UIcon v-else name="i-heroicons-photo" class="h-20 w-20 text-neutral-400" />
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
            <div class="rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
              <p class="flat-kicker text-[10px]">{{ t('detail.createdLabel') }}</p>
              <p class="mt-1 text-sm" style="color: var(--app-ink-2);">{{ formatDate(illustration.createdAt) }}</p>
            </div>
            <div class="rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
              <p class="flat-kicker text-[10px]">{{ t('detail.updatedLabel') }}</p>
              <p class="mt-1 text-sm" style="color: var(--app-ink-2);">{{ formatDate(illustration.updatedAt) }}</p>
            </div>
          </div>

          <div class="flex flex-wrap gap-2">
            <UButton :label="t('detail.saveMetadata')" color="primary" :disabled="!metadataDirty" @click="saveMetadata" />
            <UButton :label="t('detail.reset')" color="neutral" variant="outline" :disabled="!metadataDirty" @click="resetMetadata" />
            <UButton
              v-if="!illustration.isDeleted"
              :label="t('detail.moveToTrash')"
              color="error"
              variant="outline"
              @click="softDelete"
            />
            <UButton
              v-else
              :label="t('common.restore')"
              color="primary"
              variant="outline"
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

        <div class="flex flex-wrap gap-2">
          <UBadge
            v-for="tag in illustration.tags"
            :key="tag.id"
            :label="formatTagChipLabel(tag)"
            size="md"
            :color="tag.source === 'ai' ? 'info' : 'neutral'"
            variant="soft"
          >
            <template #trailing>
              <UIcon name="i-heroicons-x-mark" class="h-3 w-3 cursor-pointer" @click="removeTag(tag.id)" />
            </template>
          </UBadge>
          <span v-if="!illustration.tags.length" class="text-sm" style="color: var(--app-muted);">{{ t('detail.noTags') }}</span>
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
          <UBadge
            v-for="author in illustration.authors"
            :key="author.id"
            :label="author.name"
            size="md"
            color="neutral"
            variant="soft"
          >
            <template #trailing>
              <UIcon name="i-heroicons-x-mark" class="h-3 w-3 cursor-pointer" @click="removeAuthor(author.id)" />
            </template>
          </UBadge>
          <span v-if="!illustration.authors.length" class="text-sm" style="color: var(--app-muted);">{{ t('detail.noAuthors') }}</span>
        </div>
      </Panel>
    </div>

    <Panel :title="t('detail.filesTitle')" :eyebrow="t('detail.filesEyebrow')" :description="t('detail.filesDesc')">
      <UTable :data="fileRows" :columns="fileCols" />
    </Panel>

    <Panel
      v-if="illustration.isDeleted"
      :title="t('detail.dangerTitle')"
      :eyebrow="t('detail.dangerEyebrow')"
      :description="t('detail.dangerDesc')"
    >
      <UButton :label="t('detail.deletePermanently')" color="error" @click="() => { showHardDeleteConfirm = true }" />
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
            class="max-h-[92vh] max-w-[92vw] rounded-xl object-contain"
          >
        </div>
      </template>
    </UModal>

    <UModal v-model:open="showHardDeleteConfirm" :title="t('detail.hardDeleteTitle')">
      <template #body>
        <p class="text-sm" style="color: var(--app-muted);">
          {{ t('detail.hardDeleteDesc') }}
        </p>
      </template>
      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton :label="t('common.cancel')" color="neutral" variant="outline" @click="() => { showHardDeleteConfirm = false }" />
          <UButton :label="t('detail.deletePermanently')" color="error" @click="hardDelete" />
        </div>
      </template>
    </UModal>
  </div>
</template>

<script setup lang="ts">
import type { IllustrationDetailDto, TagListItemDto, AuthorListItemDto, PagedResult } from '~/types/api'
import { formatDate, formatDateShort, formatFileSize } from '~/utils/format'

const route = useRoute()
const router = useRouter()
const { t } = useI18n()
const { get, put, post, del } = useApi()
const toast = useToast()

const id = route.params.id as string
const zoomOpen = ref(false)
const showHardDeleteConfirm = ref(false)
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

const metadataDirty = computed(() =>
  Boolean(illustration.value) && (
    editForm.title !== (illustration.value?.title || '')
    || editForm.description !== (illustration.value?.description || '')
  ),
)

const availableTags = computed(() =>
  allTags.value
    .filter(tag => !illustration.value?.tags.some(existing => existing.id === tag.id))
    .map(tag => ({ label: tag.category ? `${tag.name} · ${tag.category}` : tag.name, value: tag.id })),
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

async function saveMetadata() {
  if (!metadataDirty.value) return
  await put(`/api/illustrations/${id}`, {
    title: editForm.title || '',
    description: editForm.description || '',
  })
  toast.add({ title: t('detail.metadataUpdated'), color: 'success' })
  refresh()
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
const { refreshActiveJobs } = useActiveJobs()

function formatTagChipLabel(tag: { name: string; category?: string; source?: string; confidence?: number }) {
  const base = tag.category ? `${tag.name} · ${tag.category}` : tag.name
  if (tag.source === 'ai' && typeof tag.confidence === 'number') {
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
  await del(`/api/illustrations/${id}`)
  toast.add({ title: t('detail.trashedToast'), color: 'success' })
  router.push('/illustrations')
}

async function restore() {
  await post(`/api/illustrations/${id}/restore`)
  toast.add({ title: t('detail.restoredToast'), color: 'success' })
  refresh()
}

async function hardDelete() {
  await del(`/api/illustrations/${id}/permanent`)
  toast.add({ title: t('detail.hardDeletedToast'), color: 'success' })
  router.push('/trash')
}
</script>
