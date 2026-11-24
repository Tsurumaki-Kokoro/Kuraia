<template>
  <div v-if="pending" class="flat-page">
    <USkeleton class="h-40 rounded-xl" />
    <USkeleton class="h-[28rem] rounded-xl" />
    <USkeleton class="h-56 rounded-xl" />
  </div>

  <div v-else-if="!illustration" class="flat-page">
    <EmptyState
      icon="i-heroicons-exclamation-circle"
      title="Illustration not found"
      description="The requested illustration record could not be loaded."
    >
      <template #actions>
        <UButton to="/illustrations" label="Back to illustrations" color="primary" />
      </template>
    </EmptyState>
  </div>

  <div v-else class="flat-page">
    <PageHeader
      :title="illustration.title || 'Untitled illustration'"
      eyebrow="Detail"
      description="Review the full image, manage metadata, and control deletion or recovery for this record."
    >
      <template #actions>
        <UButton to="/illustrations" label="Back" color="neutral" variant="outline" />
        <UButton
          :label="illustration.isFavorite ? 'Favorited' : 'Favorite'"
          :icon="illustration.isFavorite ? 'i-heroicons-star-solid' : 'i-heroicons-star'"
          :color="illustration.isFavorite ? 'warning' : 'neutral'"
          :variant="illustration.isFavorite ? 'soft' : 'outline'"
          @click="toggleFavorite"
        />
      </template>
      <template #meta>
        <UBadge variant="soft" color="neutral" :label="`Created ${formatDateShort(illustration.createdAt)}`" />
        <UBadge variant="soft" color="neutral" :label="`${illustration.files.length} files`" />
        <UBadge v-if="illustration.isDeleted" variant="soft" color="error" label="Deleted" />
      </template>
    </PageHeader>

    <div class="grid gap-4 xl:grid-cols-[1.4fr_0.6fr]">
      <Panel title="Preview" eyebrow="Image">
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

      <Panel title="Metadata" eyebrow="Edit">
        <div class="space-y-4">
          <UFormField label="Title">
            <UInput v-model="editForm.title" placeholder="Title" />
          </UFormField>

          <UFormField label="Description">
            <UTextarea v-model="editForm.description" :rows="5" placeholder="Add a concise note or source context" />
          </UFormField>

          <div class="grid gap-3 md:grid-cols-2">
            <div class="rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
              <p class="flat-kicker text-[10px]">Created</p>
              <p class="mt-1 text-sm" style="color: var(--app-ink-2);">{{ formatDate(illustration.createdAt) }}</p>
            </div>
            <div class="rounded-lg border px-4 py-3" style="border-color: var(--app-border); background: var(--app-surface-sub);">
              <p class="flat-kicker text-[10px]">Updated</p>
              <p class="mt-1 text-sm" style="color: var(--app-ink-2);">{{ formatDate(illustration.updatedAt) }}</p>
            </div>
          </div>

          <div class="flex flex-wrap gap-2">
            <UButton label="Save metadata" color="primary" :disabled="!metadataDirty" @click="saveMetadata" />
            <UButton label="Reset" color="neutral" variant="outline" :disabled="!metadataDirty" @click="resetMetadata" />
            <UButton
              v-if="!illustration.isDeleted"
              label="Move to trash"
              color="error"
              variant="outline"
              @click="softDelete"
            />
            <UButton
              v-else
              label="Restore"
              color="primary"
              variant="outline"
              @click="restore"
            />
          </div>
        </div>
      </Panel>
    </div>

    <div class="grid gap-4 xl:grid-cols-2">
      <Panel title="Tags" eyebrow="Organize" description="Attach existing tags and remove labels that no longer fit the record.">
        <template #actions>
          <USelectMenu
            v-model="tagToAdd"
            :items="availableTags"
            value-key="value"
            :placeholder="tagOptionsPending ? 'Loading tags…' : 'Add tag'"
            :search-input="{ placeholder: 'Search tags...' }"
            :disabled="tagOptionsPending"
          />
        </template>

        <div class="flex flex-wrap gap-2">
          <UBadge
            v-for="tag in illustration.tags"
            :key="tag.id"
            :label="tag.category ? `${tag.name} · ${tag.category}` : tag.name"
            size="md"
            color="neutral"
            variant="soft"
          >
            <template #trailing>
              <UIcon name="i-heroicons-x-mark" class="h-3 w-3 cursor-pointer" @click="removeTag(tag.id)" />
            </template>
          </UBadge>
          <span v-if="!illustration.tags.length" class="text-sm" style="color: var(--app-muted);">No tags assigned yet.</span>
        </div>
      </Panel>

      <Panel title="Authors" eyebrow="People" description="Link creators to this illustration so filtering and attribution stay reliable.">
        <template #actions>
          <USelectMenu
            v-model="authorToAdd"
            :items="availableAuthors"
            value-key="value"
            :placeholder="authorOptionsPending ? 'Loading authors…' : 'Add author'"
            :search-input="{ placeholder: 'Search authors...' }"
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
          <span v-if="!illustration.authors.length" class="text-sm" style="color: var(--app-muted);">No authors linked yet.</span>
        </div>
      </Panel>
    </div>

    <Panel title="Files" eyebrow="Assets" description="Every physical file attached to this illustration, including dimensions and missing-file state.">
      <UTable :data="fileRows" :columns="fileCols" />
    </Panel>

    <Panel
      v-if="illustration.isDeleted"
      title="Permanent deletion"
      eyebrow="Danger"
      description="This illustration is already in trash. Permanent deletion removes the record and its thumbnail files."
    >
      <UButton label="Delete permanently" color="error" @click="() => { showHardDeleteConfirm = true }" />
    </Panel>

    <UModal v-model:open="zoomOpen" :ui="{ content: 'max-w-[92vw] max-h-[92vh] p-0 bg-transparent shadow-none ring-0' }">
      <template #content>
        <div class="relative flex items-center justify-center">
          <button
            type="button"
            class="quick-view-action absolute right-2 top-2 z-10 bg-black/60"
            aria-label="Close preview"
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

    <UModal v-model:open="showHardDeleteConfirm" title="Permanent delete">
      <template #body>
        <p class="text-sm" style="color: var(--app-muted);">
          This permanently deletes the illustration record and its thumbnail files. This action cannot be undone.
        </p>
      </template>
      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton label="Cancel" color="neutral" variant="outline" @click="() => { showHardDeleteConfirm = false }" />
          <UButton label="Delete permanently" color="error" @click="hardDelete" />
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

const fileCols = [
  { accessorKey: 'fileName', header: 'File' },
  { accessorKey: 'path', header: 'Path' },
  { accessorKey: 'size', header: 'Size' },
  { accessorKey: 'dimensions', header: 'Dimensions' },
  { accessorKey: 'status', header: 'Status' },
]

const fileRows = computed(() => (illustration.value?.files ?? []).map(file => ({
  fileName: file.fileName,
  path: file.filePath,
  size: formatFileSize(file.fileSizeBytes),
  dimensions: `${file.width} × ${file.height}`,
  status: file.isMissing ? 'Missing' : file.fileExtension,
})))

async function saveMetadata() {
  if (!metadataDirty.value) return
  await put(`/api/illustrations/${id}`, {
    title: editForm.title || '',
    description: editForm.description || '',
  })
  toast.add({ title: 'Metadata updated', color: 'success' })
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
  toast.add({ title: 'Illustration moved to trash', color: 'success' })
  router.push('/illustrations')
}

async function restore() {
  await post(`/api/illustrations/${id}/restore`)
  toast.add({ title: 'Illustration restored', color: 'success' })
  refresh()
}

async function hardDelete() {
  await del(`/api/illustrations/${id}/permanent`)
  toast.add({ title: 'Illustration deleted permanently', color: 'success' })
  router.push('/trash')
}
</script>
