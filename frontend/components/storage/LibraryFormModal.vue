<template>
  <UModal
    v-model:open="openModel"
    :title="mode === 'create' ? t('storage.createModalTitle') : t('storage.editModalTitle')"
    :description="mode === 'create' ? t('storage.createModalDesc') : t('storage.editModalDesc')"
  >
    <template #body>
      <div class="space-y-4">
        <!-- Directory Picker (Create mode only) -->
        <div v-if="mode === 'create'" class="surface-inset space-y-3 p-3.5">
          <div class="flex items-center justify-between gap-2">
            <p class="section-label">{{ t('storage.mediaPickerLabel') }}</p>
            <div class="flex items-center gap-1.5">
              <UButton
                v-if="mediaResult?.mediaRootConfigured && mediaPath"
                :label="t('storage.mediaRootUseCurrent')"
                size="xs"
                color="neutral"
                variant="ghost"
                @click="loadMediaDir('')"
              />
              <UButton
                v-if="mediaResult?.mediaRootConfigured && mediaResult.parentPath !== null && mediaResult.parentPath !== undefined"
                :label="t('storage.mediaRootUp')"
                icon="i-heroicons-arrow-up"
                size="xs"
                color="neutral"
                variant="outline"
                @click="loadMediaDir(mediaResult.parentPath)"
              />
            </div>
          </div>

          <div v-if="loadingMedia" class="space-y-1.5">
            <USkeleton v-for="n in 3" :key="n" class="h-9 rounded-md" />
          </div>

          <UAlert
            v-else-if="!mediaResult?.mediaRootConfigured"
            :title="t('storage.mediaRootMissingTitle')"
            :description="t('storage.mediaRootMissingDesc')"
            color="warning"
            variant="soft"
          />

          <template v-else>
            <p class="truncate font-mono text-xs" style="color: var(--app-ink-2);">
              {{ t('storage.mediaRootCurrent', { path: selectedDisplayPath }) }}
            </p>

            <div v-if="!mediaResult.entries.length" class="py-2 text-xs" style="color: var(--app-muted);">
              {{ t('storage.mediaFolderEmpty') }}
            </div>

            <div v-else class="max-h-52 space-y-1 overflow-y-auto pr-1">
              <button
                v-for="entry in mediaResult.entries"
                :key="entry.relativePath"
                type="button"
                class="flex w-full items-center justify-between gap-2 rounded-md border px-3 py-2 text-left text-xs transition"
                :style="entry.isUsedByRoot
                  ? 'border-color: var(--app-border); opacity: 0.6;'
                  : 'border-color: var(--app-border); background: var(--app-surface-raised);'"
                @click="selectFolder(entry)"
              >
                <span class="flex min-w-0 items-center gap-2">
                  <UIcon name="i-heroicons-folder" class="h-4 w-4 shrink-0" style="color: var(--app-accent-2);" />
                  <span class="truncate font-medium" style="color: var(--app-ink);">{{ entry.name }}</span>
                </span>
                <UBadge
                  v-if="entry.isUsedByRoot"
                  :label="t('storage.folderUsed', { name: entry.usedByRootName || '' })"
                  color="warning"
                  variant="soft"
                  size="xs"
                />
                <UIcon v-else name="i-heroicons-chevron-right" class="h-4 w-4 shrink-0" style="color: var(--app-muted);" />
              </button>
            </div>
          </template>
        </div>

        <!-- Read-only path summary in Edit mode -->
        <div v-else-if="editingRoot" class="surface-inset space-y-1 p-3.5 text-xs">
          <p class="font-mono font-semibold" style="color: var(--app-ink);">{{ editingRoot.name }}</p>
          <p class="break-all font-mono" style="color: var(--app-muted);">{{ editingRoot.rootDirectory }}</p>
        </div>

        <!-- Names -->
        <div class="surface-inset space-y-3 p-3.5">
          <UFormField :label="t('storage.displayNameLabel')">
            <UInput v-model="form.displayName" :placeholder="t('storage.displayNamePlaceholder')" />
          </UFormField>

          <UFormField v-if="mode === 'create'" :label="t('storage.nameLabel')" :hint="t('storage.nameHint')">
            <UInput
              v-model="form.name"
              :placeholder="t('storage.namePlaceholder')"
              class="font-mono"
              @update:model-value="nameManuallyEdited = true"
            />
          </UFormField>

          <UFormField :label="t('storage.sentinelLabel')">
            <UInput v-model="form.sentinelFile" placeholder=".kuraia-root" class="font-mono" />
          </UFormField>
        </div>

        <!-- Policies -->
        <div class="surface-inset space-y-3 p-3.5">
          <div class="flex items-center justify-between gap-3">
            <span class="text-xs font-medium" style="color: var(--app-ink);">{{ t('storage.readOnlyLabel') }}</span>
            <USwitch v-model="form.readOnly" />
          </div>
          <div class="flex items-center justify-between gap-3">
            <span class="text-xs font-medium" style="color: var(--app-ink);">{{ t('storage.autoTagOnImportLabel') }}</span>
            <USwitch v-model="form.autoTagOnImport" />
          </div>
          <div class="flex items-center justify-between gap-3">
            <span class="text-xs font-medium" style="color: var(--app-ink);">{{ t('storage.autoPixivSyncOnImportLabel') }}</span>
            <USwitch v-model="form.autoPixivSyncOnImport" />
          </div>
        </div>
      </div>
    </template>

    <template #footer>
      <div class="flex flex-wrap justify-end gap-2">
        <UButton :label="t('common.cancel')" color="neutral" variant="ghost" @click="openModel = false" />
        <template v-if="mode === 'create'">
          <UButton
            :label="t('storage.createSubmitBtn')"
            color="neutral"
            variant="outline"
            :loading="submitting === 'create'"
            :disabled="!canSubmit"
            @click="submitCreate(false)"
          />
          <UButton
            :label="t('storage.createAndInitBtn')"
            icon="i-heroicons-rocket-launch"
            color="primary"
            :loading="submitting === 'init'"
            :disabled="!canSubmit"
            @click="submitCreate(true)"
          />
        </template>
        <UButton
          v-else
          :label="t('storage.saveChangesBtn')"
          color="primary"
          :loading="submitting === 'edit'"
          :disabled="!form.displayName.trim()"
          @click="submitEdit"
        />
      </div>
    </template>
  </UModal>
</template>

<script setup lang="ts">
import type {
  CreateStorageRootRequest,
  MediaBrowseResultDto,
  MediaDirectoryEntryDto,
  StorageRootStatDto,
  UpdateStorageRootRequest,
} from '~/types/api'

const props = defineProps<{
  open: boolean
  mode: 'create' | 'edit'
  editingRoot: StorageRootStatDto | null
}>()

const emit = defineEmits<{
  'update:open': [value: boolean]
  saved: [createdName?: string, goToInit?: boolean]
}>()

const { t } = useI18n()
const { get, post, put } = useApi()
const toast = useToast()

const openModel = computed({
  get: () => props.open,
  set: (v: boolean) => emit('update:open', v),
})

const mediaResult = ref<MediaBrowseResultDto | null>(null)
const mediaPath = ref('')
const loadingMedia = ref(false)
const submitting = ref<'create' | 'init' | 'edit' | null>(null)
const nameManuallyEdited = ref(false)

const form = reactive({
  name: '',
  displayName: '',
  relativePath: '',
  readOnly: false,
  sentinelFile: '',
  autoTagOnImport: false,
  autoPixivSyncOnImport: false,
})

const selectedDisplayPath = computed(() => {
  const base = mediaResult.value?.mediaRootPath || '/media'
  return mediaPath.value ? `${base}/${mediaPath.value}` : base
})

const canSubmit = computed(() =>
  Boolean(mediaResult.value?.mediaRootConfigured) &&
  Boolean(form.name.trim()) &&
  Boolean(form.displayName.trim()),
)

watch(() => props.open, (isOpen) => {
  if (!isOpen) return
  if (props.mode === 'create') {
    nameManuallyEdited.value = false
    form.name = ''
    form.displayName = ''
    form.relativePath = ''
    form.readOnly = false
    form.sentinelFile = ''
    form.autoTagOnImport = false
    form.autoPixivSyncOnImport = false
    void loadMediaDir('')
  } else if (props.editingRoot) {
    form.name = props.editingRoot.name
    form.displayName = props.editingRoot.displayName || props.editingRoot.name
    form.readOnly = Boolean(props.editingRoot.isReadOnly)
    form.sentinelFile = props.editingRoot.sentinelFile || ''
    form.autoTagOnImport = Boolean(props.editingRoot.autoTagOnImport)
    form.autoPixivSyncOnImport = Boolean(props.editingRoot.autoPixivSyncOnImport)
  }
})

async function loadMediaDir(relPath: string) {
  loadingMedia.value = true
  mediaPath.value = relPath
  form.relativePath = relPath
  try {
    const query = relPath ? `?path=${encodeURIComponent(relPath)}` : ''
    mediaResult.value = await get<MediaBrowseResultDto>(`/api/storage-roots/media-browse${query}`)
  } finally {
    loadingMedia.value = false
  }
}

function selectFolder(entry: MediaDirectoryEntryDto) {
  if (!nameManuallyEdited.value) {
    form.name = slugifyName(entry.name)
  }
  if (!form.displayName.trim()) {
    form.displayName = entry.name
  }
  void loadMediaDir(entry.relativePath)
}

function slugifyName(raw: string): string {
  const ascii = raw
    .toLowerCase()
    .replace(/[^a-z0-9_-]+/g, '-')
    .replace(/^[^a-z0-9]+|[-_]+$/g, '')
    .slice(0, 48)
  return ascii || `lib-${Date.now().toString(36).slice(-4)}`
}

async function submitCreate(goToInit: boolean) {
  submitting.value = goToInit ? 'init' : 'create'
  try {
    const payload: CreateStorageRootRequest = {
      name: form.name.trim().toLowerCase(),
      displayName: form.displayName.trim(),
      relativePath: form.relativePath,
      readOnly: form.readOnly,
      sentinelFile: form.sentinelFile.trim() || null,
      autoTagOnImport: form.autoTagOnImport,
      autoPixivSyncOnImport: form.autoPixivSyncOnImport,
    }
    const created = await post<StorageRootStatDto>('/api/storage-roots', payload)
    toast.add({ title: t('storage.createdToast'), color: 'success' })
    openModel.value = false
    emit('saved', created.name, goToInit)
  } finally {
    submitting.value = null
  }
}

async function submitEdit() {
  if (!props.editingRoot) return
  submitting.value = 'edit'
  try {
    const payload: UpdateStorageRootRequest = {
      displayName: form.displayName.trim(),
      readOnly: form.readOnly,
      sentinelFile: form.sentinelFile.trim() || null,
      autoTagOnImport: form.autoTagOnImport,
      autoPixivSyncOnImport: form.autoPixivSyncOnImport,
    }
    await put<StorageRootStatDto>(`/api/storage-roots/${encodeURIComponent(props.editingRoot.name)}`, payload)
    toast.add({ title: t('storage.updatedToast'), color: 'success' })
    openModel.value = false
    emit('saved')
  } finally {
    submitting.value = null
  }
}
</script>
