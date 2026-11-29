<template>
  <div class="space-y-4">
    <Panel :title="t('settings.tagging.title')" :eyebrow="t('settings.tagging.eyebrow')" :description="t('settings.tagging.desc')">
      <template #actions>
        <div class="flex items-center gap-2">
          <UButton :label="t('settings.resetSectionBtn')" color="neutral" variant="outline" size="sm" :loading="saving" @click="resetSection" />
          <UButton :label="t('common.save')" icon="i-heroicons-check" color="primary" size="sm" :loading="saving" @click="saveSection" />
        </div>
      </template>

      <div class="space-y-4">
        <div class="grid gap-3 md:grid-cols-2">
          <div class="surface-inset flex items-center justify-between gap-3 px-4 py-3 text-sm">
            <span style="color: var(--app-ink);">{{ t('settings.tagging.enabledLabel') }}</span>
            <USwitch v-model="taggingForm.enabled" />
          </div>
          <div class="surface-inset flex items-center justify-between gap-3 px-4 py-3 text-sm">
            <span style="color: var(--app-ink);">{{ t('settings.tagging.unloadAfterJobLabel') }}</span>
            <USwitch v-model="taggingForm.unloadAfterJob" />
          </div>
        </div>

        <div class="grid gap-4 md:grid-cols-2">
          <UFormField :label="t('settings.tagging.providerLabel')">
            <UInput :model-value="taggingForm.defaultProvider" disabled />
          </UFormField>
          <UFormField :label="t('settings.tagging.maxTagsLabel')">
            <UInput v-model.number="taggingForm.maxTagsPerIllustration" type="number" min="1" max="200" />
          </UFormField>
        </div>

        <div>
          <p class="section-label mb-2">{{ t('settings.tagging.thresholdsTitle') }}</p>
          <div class="grid gap-3 sm:grid-cols-2 md:grid-cols-5">
            <UFormField v-for="cat in thresholdCategories" :key="cat" :label="cat">
              <UInput
                v-model.number="taggingForm.categoryThresholds[cat]"
                type="number"
                min="0.05"
                max="0.95"
                step="0.05"
              />
            </UFormField>
          </div>
        </div>
      </div>
    </Panel>

    <Panel :title="t('settings.tagging.nodesTitle')" :eyebrow="t('settings.tagging.nodesEyebrow')" :description="t('settings.tagging.nodesDesc')">
      <template #actions>
        <UButton
          :label="t('settings.tagging.checkNodesBtn')"
          icon="i-heroicons-signal"
          color="neutral"
          variant="outline"
          size="sm"
          :loading="checkingNodes"
          @click="checkNodes"
        />
      </template>

      <div class="space-y-4">
        <div class="grid gap-4 md:grid-cols-2">
          <UFormField :label="t('settings.tagging.primaryNodeLabel')">
            <UInput v-model="taggingForm.httpTagger!.baseUrl" placeholder="http://tagger:8000" />
          </UFormField>
          <UFormField :label="t('settings.tagging.timeoutLabel')">
            <UInput v-model.number="taggingForm.httpTagger!.timeoutSeconds" type="number" min="10" max="600" />
          </UFormField>
          <UFormField :label="t('settings.tagging.concurrencyLabel')">
            <UInput v-model.number="taggingForm.httpTagger!.concurrencyPerNode" type="number" min="1" max="16" />
          </UFormField>
          <UFormField :label="t('settings.tagging.batchSizeLabel')">
            <UInput v-model.number="taggingForm.httpTagger!.batchSize" type="number" min="1" max="32" />
          </UFormField>
        </div>

        <div class="surface-inset flex items-center justify-between gap-3 px-4 py-3 text-sm">
          <div>
            <p style="color: var(--app-ink);">{{ t('settings.tagging.preResizeLabel') }}</p>
            <p class="text-xs" style="color: var(--app-muted);">{{ t('settings.tagging.preResizeHint') }}</p>
          </div>
          <USwitch v-model="taggingForm.httpTagger!.preResizeBeforeUpload" />
        </div>

        <div class="space-y-2">
          <p class="section-label">{{ t('settings.tagging.additionalNodesLabel') }}</p>
          <p class="text-xs" style="color: var(--app-muted);">{{ t('settings.tagging.additionalNodesHint') }}</p>
          <div class="flex gap-2">
            <UInput
              v-model="newNodeUrl"
              :placeholder="t('settings.tagging.additionalNodePlaceholder')"
              class="flex-1"
              @keyup.enter="addAdditionalNode"
            />
            <UButton
              :label="t('settings.tagging.addNodeBtn')"
              icon="i-heroicons-plus"
              color="neutral"
              variant="outline"
              @click="addAdditionalNode"
            />
          </div>

          <div v-if="taggingForm.httpTagger!.additionalEndpoints.length" class="space-y-1.5 pt-1">
            <div
              v-for="(endpoint, idx) in taggingForm.httpTagger!.additionalEndpoints"
              :key="`${endpoint}-${idx}`"
              class="surface-inset flex items-center justify-between gap-2 px-3 py-2 text-xs"
            >
              <span class="truncate font-mono" style="color: var(--app-ink);">{{ endpoint }}</span>
              <UButton
                icon="i-heroicons-x-mark"
                color="neutral"
                variant="ghost"
                size="xs"
                @click="removeAdditionalNode(idx)"
              />
            </div>
          </div>
        </div>

        <div class="space-y-2 pt-1">
          <div v-if="nodeStatuses.length" class="grid gap-2 sm:grid-cols-2">
            <div
              v-for="node in nodeStatuses"
              :key="node.baseUrl"
              class="surface-inset flex items-start justify-between gap-3 px-3.5 py-2.5 text-xs"
            >
              <div class="min-w-0 flex-1 space-y-1">
                <div class="flex items-center gap-1.5">
                  <UBadge
                    :label="node.isPrimary ? t('settings.tagging.nodePrimaryBadge') : t('settings.tagging.nodeWorkerBadge')"
                    :color="node.isPrimary ? 'primary' : 'neutral'"
                    variant="soft"
                    size="xs"
                  />
                  <span class="truncate font-mono font-medium" style="color: var(--app-ink);">{{ node.baseUrl }}</span>
                </div>
                <p v-if="node.isReady" style="color: var(--app-muted);">
                  {{ node.executionProvider }} · {{ node.modelVersion || 'ONNX' }} · {{ node.latencyMs ?? 0 }}ms
                </p>
                <p v-else class="truncate" style="color: var(--app-danger);">
                  {{ node.reason || t('settings.tagging.nodeOffline') }}
                </p>
              </div>
              <UBadge
                :label="node.isReady ? t('settings.tagging.nodeOnline') : t('settings.tagging.nodeOffline')"
                :color="node.isReady ? 'success' : 'error'"
                variant="soft"
                size="xs"
              />
            </div>
          </div>
          <p v-else class="text-xs" style="color: var(--app-muted);">
            {{ t('settings.tagging.noNodesDetected') }}
          </p>
        </div>
      </div>
    </Panel>

    <Panel :title="t('settings.tagging.llmTitle')" :eyebrow="t('settings.tagging.llmEyebrow')" :description="t('settings.tagging.llmDesc')">
      <div class="space-y-4">
        <div class="surface-inset flex items-center justify-between gap-3 px-4 py-3 text-sm">
          <span style="color: var(--app-ink);">{{ t('settings.tagging.llmEnabledLabel') }}</span>
          <USwitch v-model="taggingForm.externalLlm.enabled" />
        </div>

        <div class="grid gap-4 md:grid-cols-2">
          <UFormField :label="t('settings.tagging.llmProtocolLabel')">
            <USelect v-model="taggingForm.externalLlm.protocol" :items="protocolOptions" class="w-full" />
          </UFormField>
          <UFormField :label="t('settings.tagging.llmTimeoutLabel')">
            <UInput v-model.number="taggingForm.externalLlm.timeoutSeconds" type="number" min="5" max="600" />
          </UFormField>
          <UFormField :label="t('settings.tagging.llmBaseUrlLabel')">
            <UInput v-model="taggingForm.externalLlm.baseUrl" placeholder="http://localhost:11434" />
          </UFormField>
          <UFormField :label="t('settings.tagging.llmModelLabel')">
            <UInput v-model="taggingForm.externalLlm.model" placeholder="e.g. qwen2.5vl:7b" />
          </UFormField>
        </div>
      </div>
    </Panel>
  </div>
</template>

<script setup lang="ts">
import type { AutoTaggerNodeStatusDto, AutoTaggingSettingsDto, AutoTaggingStatusDto, RuntimeSettingsDto } from '~/types/api'

const props = defineProps<{
  settings: RuntimeSettingsDto
}>()

const emit = defineEmits<{
  updated: [next: RuntimeSettingsDto]
}>()

const { t } = useI18n()
const { get, put, post } = useApi()
const toast = useToast()

const saving = ref(false)
const checkingNodes = ref(false)
const newNodeUrl = ref('')
const nodeStatuses = ref<AutoTaggerNodeStatusDto[]>([])
const thresholdCategories = ['general', 'character', 'copyright', 'style', 'meta']
const protocolOptions = [
  { label: 'OpenAI Compatible', value: 'openai' },
  { label: 'Ollama', value: 'ollama' },
]

function cloneAutoTagging(src: AutoTaggingSettingsDto): AutoTaggingSettingsDto {
  return {
    enabled: src.enabled,
    defaultProvider: src.defaultProvider,
    maxTagsPerIllustration: src.maxTagsPerIllustration,
    unloadAfterJob: src.unloadAfterJob,
    categoryThresholds: {
      general: src.categoryThresholds.general ?? 0.3,
      character: src.categoryThresholds.character ?? 0.45,
      copyright: src.categoryThresholds.copyright ?? 0.35,
      style: src.categoryThresholds.style ?? 0.35,
      meta: src.categoryThresholds.meta ?? 0.3,
    },
    httpTagger: {
      baseUrl: src.httpTagger?.baseUrl ?? 'http://tagger:8000',
      additionalEndpoints: [...(src.httpTagger?.additionalEndpoints ?? [])],
      timeoutSeconds: src.httpTagger?.timeoutSeconds ?? 120,
      concurrencyPerNode: src.httpTagger?.concurrencyPerNode ?? 2,
      batchSize: src.httpTagger?.batchSize ?? 4,
      preResizeBeforeUpload: src.httpTagger?.preResizeBeforeUpload ?? true,
      preResizeMaxEdge: src.httpTagger?.preResizeMaxEdge ?? 1008,
    },
    externalLlm: { ...src.externalLlm },
  }
}

const taggingForm = ref<AutoTaggingSettingsDto>(cloneAutoTagging(props.settings.autoTagging))

watch(() => props.settings.autoTagging, (next) => {
  taggingForm.value = cloneAutoTagging(next)
}, { deep: true })

function addAdditionalNode() {
  const trimmed = newNodeUrl.value.trim().replace(/\/+$/, '')
  if (!trimmed) return
  const list = taggingForm.value.httpTagger!.additionalEndpoints
  if (!list.some(u => u.toLowerCase() === trimmed.toLowerCase())) {
    list.push(trimmed)
  }
  newNodeUrl.value = ''
}

function removeAdditionalNode(index: number) {
  taggingForm.value.httpTagger!.additionalEndpoints.splice(index, 1)
}

async function checkNodes() {
  checkingNodes.value = true
  try {
    const status = await get<AutoTaggingStatusDto>('/api/tagging/status')
    nodeStatuses.value = status.nodes ?? []
  } finally {
    checkingNodes.value = false
  }
}

onMounted(() => {
  void checkNodes()
})

async function saveSection() {
  saving.value = true
  try {
    const updated = await put<RuntimeSettingsDto>('/api/settings', {
      autoTagging: {
        ...taggingForm.value,
        maxTagsPerIllustration: Number(taggingForm.value.maxTagsPerIllustration) || 60,
        categoryThresholds: { ...taggingForm.value.categoryThresholds },
        httpTagger: {
          baseUrl: taggingForm.value.httpTagger?.baseUrl.trim() ?? '',
          additionalEndpoints: [...(taggingForm.value.httpTagger?.additionalEndpoints ?? [])],
          timeoutSeconds: Number(taggingForm.value.httpTagger?.timeoutSeconds) || 120,
          concurrencyPerNode: Number(taggingForm.value.httpTagger?.concurrencyPerNode) || 2,
          batchSize: Number(taggingForm.value.httpTagger?.batchSize) || 4,
          preResizeBeforeUpload: Boolean(taggingForm.value.httpTagger?.preResizeBeforeUpload ?? true),
          preResizeMaxEdge: Number(taggingForm.value.httpTagger?.preResizeMaxEdge) || 1008,
        },
        externalLlm: {
          ...taggingForm.value.externalLlm,
          timeoutSeconds: Number(taggingForm.value.externalLlm.timeoutSeconds) || 120,
        },
      },
    })
    emit('updated', updated)
    toast.add({ title: t('settings.savedToast'), color: 'success' })
    await checkNodes()
  } finally {
    saving.value = false
  }
}

async function resetSection() {
  saving.value = true
  try {
    const updated = await post<RuntimeSettingsDto>('/api/settings/reset', { section: 'auto-tagging' })
    emit('updated', updated)
    toast.add({ title: t('settings.resetToast'), color: 'success' })
    await checkNodes()
  } finally {
    saving.value = false
  }
}
</script>
