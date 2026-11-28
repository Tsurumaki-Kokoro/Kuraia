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
          <label class="flex cursor-pointer items-center justify-between gap-3 rounded-lg border px-4 py-3 text-sm" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <span style="color: var(--app-ink);">{{ t('settings.tagging.enabledLabel') }}</span>
            <input v-model="taggingForm.enabled" type="checkbox" class="rounded">
          </label>
          <label class="flex cursor-pointer items-center justify-between gap-3 rounded-lg border px-4 py-3 text-sm" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <span style="color: var(--app-ink);">{{ t('settings.tagging.unloadAfterJobLabel') }}</span>
            <input v-model="taggingForm.unloadAfterJob" type="checkbox" class="rounded">
          </label>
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
          <p class="flat-kicker mb-2 text-[10px]">{{ t('settings.tagging.thresholdsTitle') }}</p>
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

    <Panel :title="t('settings.tagging.llmTitle')" :eyebrow="t('settings.tagging.llmEyebrow')" :description="t('settings.tagging.llmDesc')">
      <div class="space-y-4">
        <label class="flex cursor-pointer items-center justify-between gap-3 rounded-lg border px-4 py-3 text-sm" style="border-color: var(--app-border); background: var(--app-surface-sub);">
          <span style="color: var(--app-ink);">{{ t('settings.tagging.llmEnabledLabel') }}</span>
          <input v-model="taggingForm.externalLlm.enabled" type="checkbox" class="rounded">
        </label>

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
import type { AutoTaggingSettingsDto, RuntimeSettingsDto } from '~/types/api'

const props = defineProps<{
  settings: RuntimeSettingsDto
}>()

const emit = defineEmits<{
  updated: [next: RuntimeSettingsDto]
}>()

const { t } = useI18n()
const { put, post } = useApi()
const toast = useToast()

const saving = ref(false)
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
    externalLlm: { ...src.externalLlm },
  }
}

const taggingForm = ref<AutoTaggingSettingsDto>(cloneAutoTagging(props.settings.autoTagging))

watch(() => props.settings.autoTagging, (next) => {
  taggingForm.value = cloneAutoTagging(next)
}, { deep: true })

async function saveSection() {
  saving.value = true
  try {
    const updated = await put<RuntimeSettingsDto>('/api/settings', {
      autoTagging: {
        ...taggingForm.value,
        maxTagsPerIllustration: Number(taggingForm.value.maxTagsPerIllustration) || 60,
        categoryThresholds: { ...taggingForm.value.categoryThresholds },
        externalLlm: {
          ...taggingForm.value.externalLlm,
          timeoutSeconds: Number(taggingForm.value.externalLlm.timeoutSeconds) || 120,
        },
      },
    })
    emit('updated', updated)
    toast.add({ title: t('settings.savedToast'), color: 'success' })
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
  } finally {
    saving.value = false
  }
}
</script>
