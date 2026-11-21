<template>
  <UModal
    v-model:open="open"
    fullscreen
    title="Illustration viewer"
    description="Preview the image and edit illustration metadata."
    :close="false"
    :ui="{ content: 'p-0 overflow-hidden bg-black ring-0' }"
  >
    <template #content>
      <div class="quick-view-shell">
        <main class="quick-view-stage">
          <div class="quick-view-topbar">
            <div class="flex min-w-0 items-center gap-2">
              <button type="button" class="quick-view-action" aria-label="Close viewer" title="Close" @click="open = false">
                <UIcon name="i-heroicons-x-mark" class="h-5 w-5" />
              </button>
              <p class="hidden truncate text-sm font-medium text-white/80 md:block">
                {{ currentTitle }}
              </p>
            </div>

            <div class="flex items-center gap-1">
              <button
                type="button"
                class="quick-view-action"
                :class="current?.isFavorite ? 'quick-view-action-on' : ''"
                :disabled="!current || actionBusy"
                aria-label="Toggle favorite"
                title="Favorite"
                @click="toggleFavorite"
              >
                <UIcon :name="current?.isFavorite ? 'i-heroicons-star-solid' : 'i-heroicons-star'" class="h-5 w-5" />
              </button>
              <button
                type="button"
                class="quick-view-action"
                :disabled="!mainFile"
                aria-label="Copy file path"
                title="Copy path"
                @click="copyPath"
              >
                <UIcon name="i-heroicons-clipboard-document" class="h-5 w-5" />
              </button>
              <NuxtLink
                v-if="current"
                :to="`/illustrations/${current.id}`"
                class="quick-view-action"
                aria-label="Open detail"
                title="Open detail"
                @click="open = false"
              >
                <UIcon name="i-heroicons-arrow-top-right-on-square" class="h-5 w-5" />
              </NuxtLink>
              <button
                type="button"
                class="quick-view-action"
                aria-label="Toggle info panel"
                :title="panelOpen ? 'Hide info' : 'Show info'"
                @click="panelOpen = !panelOpen"
              >
                <UIcon name="i-heroicons-information-circle" class="h-5 w-5" />
              </button>
              <button
                type="button"
                class="quick-view-action quick-view-action-danger"
                :disabled="!current || actionBusy"
                aria-label="Move to trash"
                title="Move to trash"
                @click="confirmTrashOpen = true"
              >
                <UIcon name="i-heroicons-trash" class="h-5 w-5" />
              </button>
            </div>
          </div>

          <div class="quick-view-canvas">
            <USkeleton v-if="pending" class="h-[70vh] w-[min(70vw,48rem)] rounded-lg bg-white/10" />
            <img
              v-else-if="mainFile"
              :key="mainFile.id"
              :src="`/api/images/${mainFile.id}/full`"
              :alt="currentTitle"
              class="quick-view-image"
            >
            <div v-else class="flex flex-col items-center gap-3 text-white/50">
              <UIcon name="i-heroicons-photo" class="h-16 w-16" />
              <p class="text-sm">No image available</p>
            </div>
          </div>

          <button
            v-if="hasPrev"
            type="button"
            class="quick-view-nav quick-view-nav-left"
            aria-label="Previous image"
            @click="prev"
          >
            <UIcon name="i-heroicons-chevron-left" class="h-6 w-6" />
          </button>
          <button
            v-if="hasNext"
            type="button"
            class="quick-view-nav quick-view-nav-right"
            aria-label="Next image"
            @click="next"
          >
            <UIcon name="i-heroicons-chevron-right" class="h-6 w-6" />
          </button>

          <div v-if="itemIds.length > 1" class="quick-view-counter">
            {{ internalIndex + 1 }} / {{ itemIds.length }}
          </div>
        </main>

        <aside v-if="panelOpen" class="quick-view-info">
          <div class="flex items-start justify-between gap-3 border-b border-neutral-200 px-5 py-4">
            <div class="min-w-0">
              <p class="flat-kicker mb-1">Information</p>
              <h2 class="line-clamp-2 text-[15px] font-semibold leading-snug text-neutral-950">
                {{ currentTitle }}
              </h2>
            </div>
            <button type="button" class="tool-button h-8 w-8 justify-center p-0 lg:hidden" aria-label="Close info" @click="panelOpen = false">
              <UIcon name="i-heroicons-x-mark" class="h-4 w-4" />
            </button>
          </div>

          <div class="flat-scroll min-h-0 flex-1 space-y-5 overflow-y-auto px-5 py-4">
            <section>
              <p class="flat-kicker mb-2">Details</p>
              <div v-if="pending" class="space-y-2">
                <USkeleton class="h-5 w-36" />
                <USkeleton class="h-5 w-52" />
                <USkeleton class="h-5 w-44" />
              </div>
              <div v-else class="space-y-2 text-[13px] text-neutral-600">
                <p v-if="current">Created {{ formatDate(current.createdAt) }}</p>
                <p v-if="current">Updated {{ formatDate(current.updatedAt) }}</p>
                <p v-if="mainFile">{{ mainFile.width }} x {{ mainFile.height }} px</p>
                <p v-if="mainFile">{{ formatFileSize(mainFile.fileSizeBytes) }} · {{ mainFile.fileExtension }}</p>
                <p v-if="mainFile?.isMissing" class="font-medium text-red-600">Physical file is missing</p>
                <p v-if="mainFile" class="break-all font-mono text-[11px] text-neutral-500">{{ mainFile.filePath }}</p>
              </div>
            </section>

            <section>
              <div class="mb-2 flex items-center justify-between gap-2">
                <p class="flat-kicker">Tags</p>
                <USelectMenu
                  v-model="tagIdsToAdd"
                  :items="availableTagOptions"
                  value-key="value"
                  multiple
                  :search-input="{ placeholder: 'Search tags...' }"
                  placeholder="Add tags"
                  class="w-40"
                  :disabled="!availableTagOptions.length || actionBusy"
                />
              </div>
              <div class="flex flex-wrap gap-1.5">
                <button
                  v-for="tag in current?.tags ?? []"
                  :key="tag.id"
                  type="button"
                  class="quick-meta-chip"
                  @click="removeTag(tag.id)"
                >
                  {{ tag.category ? `${tag.name} · ${tag.category}` : tag.name }}
                  <UIcon name="i-heroicons-x-mark" class="h-3 w-3 opacity-60" />
                </button>
                <p v-if="!pending && !(current?.tags.length)" class="text-sm text-neutral-500">No tags assigned.</p>
              </div>
              <UButton
                v-if="tagIdsToAdd.length"
                label="Add selected tags"
                color="neutral"
                variant="outline"
                size="sm"
                class="mt-3"
                :loading="actionBusy"
                @click="addSelectedTags"
              />
            </section>

            <section>
              <div class="mb-2 flex items-center justify-between gap-2">
                <p class="flat-kicker">Authors</p>
                <USelectMenu
                  v-model="authorIdsToAdd"
                  :items="availableAuthorOptions"
                  value-key="value"
                  multiple
                  :search-input="{ placeholder: 'Search authors...' }"
                  placeholder="Add authors"
                  class="w-44"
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
                  {{ author.name }}
                  <UIcon name="i-heroicons-x-mark" class="h-3 w-3 opacity-60" />
                </button>
                <p v-if="!pending && !(current?.authors.length)" class="text-sm text-neutral-500">No authors linked.</p>
              </div>
              <UButton
                v-if="authorIdsToAdd.length"
                label="Add selected authors"
                color="neutral"
                variant="outline"
                size="sm"
                class="mt-3"
                :loading="actionBusy"
                @click="addSelectedAuthors"
              />
            </section>
          </div>
        </aside>
      </div>
    </template>
  </UModal>

  <UModal
    v-model:open="confirmTrashOpen"
    title="Move to trash"
    description="Move the current illustration to trash."
  >
    <template #body>
      <p class="text-sm text-neutral-600">
        This moves the current illustration to trash. You can restore it later from the Trash page.
      </p>
    </template>
    <template #footer>
      <div class="flex justify-end gap-2">
        <UButton label="Cancel" color="neutral" variant="outline" @click="confirmTrashOpen = false" />
        <UButton label="Move to trash" color="error" :loading="actionBusy" @click="trashCurrent" />
      </div>
    </template>
  </UModal>
</template>

<script setup lang="ts">
import type { IllustrationDetailDto } from '~/types/api'
import { formatDate, formatFileSize } from '~/utils/format'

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
}>()

const open = defineModel<boolean>('open', { default: false })
const { get, put, post, del } = useApi()
const toast = useToast()

const internalIndex = ref(props.currentIndex)
const current = ref<IllustrationDetailDto | null>(null)
const pending = ref(false)
const actionBusy = ref(false)
const panelOpen = ref(true)
const confirmTrashOpen = ref(false)
const tagIdsToAdd = ref<string[]>([])
const authorIdsToAdd = ref<string[]>([])

const currentId = computed(() => props.itemIds[internalIndex.value])
const mainFile = computed(() => current.value?.files[0])
const currentTitle = computed(() => current.value?.title || mainFile.value?.fileName || 'Untitled illustration')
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
    panelOpen.value = window.innerWidth >= 1024
    loadCurrent()
  }
})

watch(currentId, () => {
  if (open.value) loadCurrent()
})

async function loadCurrent() {
  if (!currentId.value) return

  pending.value = true
  tagIdsToAdd.value = []
  authorIdsToAdd.value = []
  try {
    current.value = await get<IllustrationDetailDto>(`/api/illustrations/${currentId.value}`)
  } finally {
    pending.value = false
  }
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
  if (!mainFile.value) return
  try {
    await navigator.clipboard.writeText(mainFile.value.filePath)
    toast.add({ title: 'Path copied', color: 'success' })
  } catch {
    toast.add({ title: 'Copy failed', color: 'warning' })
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
    toast.add({ title: 'Moved to trash', color: 'success' })
  } finally {
    actionBusy.value = false
  }
}

function onKeyDown(e: KeyboardEvent) {
  if (!open.value || confirmTrashOpen.value) return
  if (e.key === 'ArrowLeft') { e.preventDefault(); prev() }
  if (e.key === 'ArrowRight') { e.preventDefault(); next() }
  if (e.key === 'i') { e.preventDefault(); panelOpen.value = !panelOpen.value }
}

onMounted(() => window.addEventListener('keydown', onKeyDown))
onUnmounted(() => window.removeEventListener('keydown', onKeyDown))
</script>
