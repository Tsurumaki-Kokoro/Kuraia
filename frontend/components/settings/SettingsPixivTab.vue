<template>
  <div class="space-y-4">
    <Panel :title="t('settings.pixiv.authTitle')" :eyebrow="t('settings.pixiv.authEyebrow')" :description="t('settings.pixiv.authDesc')">
      <template #actions>
        <UBadge
          v-if="pixivStatus"
          :label="pixivStatus.isConfigured ? t('import.pixivConfigured') : t('import.pixivNotConfigured')"
          :color="pixivStatus.isConfigured ? 'success' : 'warning'"
          variant="soft"
        />
      </template>

      <div class="space-y-4">
        <USkeleton v-if="loadingPixivStatus && !pixivStatus" class="h-14 rounded-lg" />
        <div v-else-if="pixivStatus" class="flex flex-wrap items-center justify-between gap-3 rounded-lg border px-4 py-3 text-xs" style="border-color: var(--app-border); background: var(--app-surface-sub);">
          <div>
            <p class="font-semibold" style="color: var(--app-ink);">
              {{ pixivStatus.accountUserName || (pixivStatus.isConfigured ? pixivStatus.tokenSource : t('import.pixivNoAccount')) }}
            </p>
            <p class="mt-0.5" style="color: var(--app-muted);">
              {{ pixivStatus.proxyConfigured ? t('import.pixivProxyOn') : t('import.pixivProxyOff') }} · {{ pixivStatus.acceptLanguage }}
            </p>
          </div>
          <UButton
            v-if="pixivStatus.tokenSource === 'store'"
            :label="t('import.pixivClearTokenBtn')"
            color="error"
            variant="ghost"
            size="xs"
            :loading="authBusy"
            @click="clearPixivToken"
          />
        </div>

        <div class="grid gap-4 md:grid-cols-2">
          <div class="space-y-3 rounded-lg border p-3.5" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <p class="text-xs font-semibold" style="color: var(--app-ink);">{{ t('import.pixivOAuthStepTitle') }}</p>
            <p class="text-xs" style="color: var(--app-muted);">{{ t('import.pixivOAuthStepDesc') }}</p>
            <div class="flex flex-wrap gap-2">
              <UButton :label="t('import.pixivGenerateLoginUrl')" icon="i-heroicons-link" color="primary" variant="soft" size="sm" :loading="authBusy" @click="startPixivOAuth" />
              <UButton v-if="oauth.loginUrl" :to="oauth.loginUrl" target="_blank" :label="t('import.pixivOpenLoginPage')" icon="i-heroicons-arrow-top-right-on-square" color="neutral" variant="outline" size="sm" />
              <UButton v-if="oauth.loginUrl" :label="t('import.pixivCopyLoginUrl')" icon="i-heroicons-clipboard-document" color="neutral" variant="ghost" size="sm" @click="copyText(oauth.loginUrl)" />
            </div>
            <div v-if="oauth.loginUrl" class="space-y-2 pt-1">
              <UFormField :label="t('import.pixivCallbackInputLabel')">
                <UInput v-model="oauth.codeInput" :placeholder="t('import.pixivCallbackInputPlaceholder')" />
              </UFormField>
              <UButton :label="t('import.pixivExchangeCodeBtn')" color="primary" size="sm" :loading="authBusy" :disabled="!oauth.codeInput.trim()" @click="exchangePixivOAuthCode" />
            </div>
          </div>

          <div class="space-y-3 rounded-lg border p-3.5" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <p class="text-xs font-semibold" style="color: var(--app-ink);">{{ t('import.pixivManualTokenTitle') }}</p>
            <UFormField :label="t('import.pixivRefreshTokenLabel')">
              <UInput v-model="manualTokenInput" type="password" :placeholder="t('import.pixivRefreshTokenPlaceholder')" />
            </UFormField>
            <UButton :label="t('import.pixivSaveTokenBtn')" color="neutral" variant="outline" size="sm" :loading="authBusy" :disabled="!manualTokenInput.trim()" @click="saveManualPixivToken" />
          </div>
        </div>

        <div v-if="lastSavedToken" class="rounded-lg border p-3 text-xs" style="border-color: var(--app-border); background: var(--app-surface-sub);">
          <div class="flex items-center justify-between gap-2">
            <span class="font-semibold" style="color: var(--app-ink);">{{ t('import.pixivTokenBackupHint') }}</span>
            <UButton :label="t('import.pixivCopyToken')" size="xs" color="neutral" variant="outline" @click="copyText(lastSavedToken)" />
          </div>
          <p class="mt-1 break-all font-mono text-[11px]" style="color: var(--app-muted);">{{ lastSavedToken }}</p>
        </div>

        <p v-if="authError" class="text-xs text-danger">{{ authError }}</p>
      </div>
    </Panel>

    <Panel :title="t('settings.pixiv.syncTitle')" :eyebrow="t('settings.pixiv.syncEyebrow')" :description="t('settings.pixiv.syncDesc')">
      <template #actions>
        <div class="flex items-center gap-2">
          <UButton :label="t('settings.resetSectionBtn')" color="neutral" variant="outline" size="sm" :loading="saving" @click="resetSection" />
          <UButton :label="t('common.save')" icon="i-heroicons-check" color="primary" size="sm" :loading="saving" @click="saveSection" />
        </div>
      </template>

      <div class="space-y-4">
        <div class="grid gap-3 md:grid-cols-3">
          <label class="flex cursor-pointer items-center justify-between gap-3 rounded-lg border px-3.5 py-2.5 text-xs" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <span style="color: var(--app-ink);">{{ t('settings.pixiv.enabledLabel') }}</span>
            <input v-model="pixivForm.enabled" type="checkbox" class="rounded">
          </label>
          <label class="flex cursor-pointer items-center justify-between gap-3 rounded-lg border px-3.5 py-2.5 text-xs" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <span style="color: var(--app-ink);">{{ t('settings.pixiv.syncTagsLabel') }}</span>
            <input v-model="pixivForm.syncTags" type="checkbox" class="rounded">
          </label>
          <label class="flex cursor-pointer items-center justify-between gap-3 rounded-lg border px-3.5 py-2.5 text-xs" style="border-color: var(--app-border); background: var(--app-surface-sub);">
            <span style="color: var(--app-ink);">{{ t('settings.pixiv.downloadAvatarsLabel') }}</span>
            <input v-model="pixivForm.downloadAuthorAvatars" type="checkbox" class="rounded">
          </label>
        </div>

        <div class="grid gap-4 md:grid-cols-2">
          <UFormField :label="t('settings.pixiv.proxyLabel')">
            <UInput v-model="proxyUrlInput" placeholder="http://127.0.0.1:7890" />
          </UFormField>
          <UFormField :label="t('settings.pixiv.acceptLanguageLabel')">
            <USelect v-model="pixivForm.acceptLanguage" :items="languageOptions" class="w-full" />
          </UFormField>
        </div>

        <div class="grid gap-4 sm:grid-cols-2 md:grid-cols-4">
          <UFormField :label="t('settings.pixiv.minDelayLabel')">
            <UInput v-model.number="pixivForm.minDelayMs" type="number" min="200" max="60000" />
          </UFormField>
          <UFormField :label="t('settings.pixiv.maxDelayLabel')">
            <UInput v-model.number="pixivForm.maxDelayMs" type="number" min="200" max="120000" />
          </UFormField>
          <UFormField :label="t('settings.pixiv.maxRetriesLabel')">
            <UInput v-model.number="pixivForm.maxRetriesOnRateLimit" type="number" min="0" max="10" />
          </UFormField>
          <UFormField :label="t('settings.pixiv.maxFailuresLabel')">
            <UInput v-model.number="pixivForm.maxConsecutiveFailures" type="number" min="1" max="50" />
          </UFormField>
        </div>
      </div>
    </Panel>

    <Panel
      :title="t('settings.pixiv.patternsTitle')"
      :eyebrow="t('settings.pixiv.patternsEyebrow')"
      :description="t('settings.pixiv.patternsDesc', { pidGroup: '(?<pid>\\d+)', pageGroup: '(?<page>\\d+)' })"
    >
      <div class="space-y-4">
        <div class="flex flex-wrap gap-2">
          <UInput
            v-model="newPatternInput"
            class="w-full min-w-0 flex-1 font-mono sm:min-w-[16rem]"
            :placeholder="t('settings.pixiv.patternPlaceholder', { example: '^px_(?<pid>\\d{6,10})_(?<page>\\d+)$' })"
            @keyup.enter="addPattern"
          />
          <UButton :label="t('settings.pixiv.addPatternBtn')" icon="i-heroicons-plus" color="neutral" variant="outline" :disabled="!newPatternInput.trim()" @click="addPattern" />
          <UButton :label="t('common.save')" icon="i-heroicons-check" color="primary" :loading="saving" @click="saveSection" />
        </div>

        <div v-if="pixivForm.customFilenamePatterns.length" class="space-y-1.5">
          <div
            v-for="(pat, idx) in pixivForm.customFilenamePatterns"
            :key="`${pat}-${idx}`"
            class="flex items-center justify-between gap-2 rounded-lg border px-3 py-2 text-xs"
            style="border-color: var(--app-border); background: var(--app-surface-sub);"
          >
            <code class="truncate font-mono" style="color: var(--app-ink);">{{ pat }}</code>
            <UButton
              icon="i-heroicons-trash"
              color="error"
              variant="ghost"
              size="xs"
              :aria-label="t('common.delete')"
              :title="t('common.delete')"
              @click="removePattern(idx)"
            />
          </div>
        </div>
        <p v-else class="text-xs" style="color: var(--app-muted);">{{ t('settings.pixiv.noCustomPatterns') }}</p>

        <div class="space-y-2 rounded-lg border p-3.5" style="border-color: var(--app-border); background: var(--app-surface-sub);">
          <p class="text-xs font-semibold" style="color: var(--app-ink);">{{ t('settings.pixiv.testerTitle') }}</p>
          <div class="flex flex-wrap gap-2">
            <UInput v-model="testSamplePath" class="w-full min-w-0 flex-1 font-mono sm:min-w-[16rem]" :placeholder="t('settings.pixiv.testerPlaceholder')" @keyup.enter="runPatternTest" />
            <UButton :label="t('settings.pixiv.testerBtn')" color="primary" variant="soft" size="sm" :loading="testingPattern" :disabled="!testSamplePath.trim()" @click="runPatternTest" />
          </div>
          <div v-if="testResult" class="text-xs">
            <p v-if="testResult.error" class="text-danger">{{ testResult.error }}</p>
            <p v-else-if="testResult.matched" style="color: var(--app-ok);">
              {{ t('settings.pixiv.testerMatched', { pid: testResult.pid, page: testResult.pageIndex ?? '—', rule: testResult.matchedRule }) }}
            </p>
            <p v-else style="color: var(--app-muted);">{{ t('settings.pixiv.testerNotMatched') }}</p>
          </div>
        </div>
      </div>
    </Panel>
  </div>
</template>

<script setup lang="ts">
import type {
  PixivAuthResultDto,
  PixivOAuthStartResponseDto,
  PixivSettingsDto,
  PixivStatusDto,
  RuntimeSettingsDto,
  TestPixivPatternResultDto,
} from '~/types/api'

const props = defineProps<{
  settings: RuntimeSettingsDto
}>()

const emit = defineEmits<{
  updated: [next: RuntimeSettingsDto]
}>()

const { t } = useI18n()
const { get, post, put, del } = useApi()
const toast = useToast()

const saving = ref(false)
const authBusy = ref(false)
const authError = ref('')
const manualTokenInput = ref('')
const lastSavedToken = ref('')
const pixivStatus = ref<PixivStatusDto | null>(null)
const loadingPixivStatus = ref(true)
const oauth = reactive({ loginUrl: '', state: '', codeInput: '' })

const pixivForm = ref<PixivSettingsDto>({
  ...props.settings.pixiv,
  customFilenamePatterns: [...props.settings.pixiv.customFilenamePatterns],
})
const proxyUrlInput = ref(props.settings.pixiv.proxyUrl || '')
const newPatternInput = ref('')
const testSamplePath = ref('')
const testingPattern = ref(false)
const testResult = ref<TestPixivPatternResultDto | null>(null)

const languageOptions = [
  { label: '简体中文 (zh-cn)', value: 'zh-cn' },
  { label: '日本語 (ja)', value: 'ja' },
  { label: 'English (en)', value: 'en' },
]

watch(() => props.settings.pixiv, (next) => {
  pixivForm.value = {
    ...next,
    customFilenamePatterns: [...next.customFilenamePatterns],
  }
  proxyUrlInput.value = next.proxyUrl || ''
}, { deep: true })

async function loadPixivStatus() {
  loadingPixivStatus.value = true
  try {
    pixivStatus.value = await get<PixivStatusDto>('/api/pixiv/status')
  } catch {
    // Ignore if backend unavailable
  } finally {
    loadingPixivStatus.value = false
  }
}

onMounted(() => {
  void loadPixivStatus()
})

async function saveSection() {
  saving.value = true
  try {
    const updated = await put<RuntimeSettingsDto>('/api/settings', {
      pixiv: {
        ...pixivForm.value,
        proxyUrl: proxyUrlInput.value.trim() || null,
        minDelayMs: Number(pixivForm.value.minDelayMs) || 1500,
        maxDelayMs: Number(pixivForm.value.maxDelayMs) || 3000,
        maxRetriesOnRateLimit: Number(pixivForm.value.maxRetriesOnRateLimit) || 3,
        maxConsecutiveFailures: Number(pixivForm.value.maxConsecutiveFailures) || 5,
      },
    })
    emit('updated', updated)
    await loadPixivStatus()
    toast.add({ title: t('settings.savedToast'), color: 'success' })
  } finally {
    saving.value = false
  }
}

async function resetSection() {
  saving.value = true
  try {
    const updated = await post<RuntimeSettingsDto>('/api/settings/reset', { section: 'pixiv' })
    emit('updated', updated)
    await loadPixivStatus()
    toast.add({ title: t('settings.resetToast'), color: 'success' })
  } finally {
    saving.value = false
  }
}

function addPattern() {
  const trimmed = newPatternInput.value.trim()
  if (!trimmed) return
  if (!pixivForm.value.customFilenamePatterns.includes(trimmed)) {
    pixivForm.value.customFilenamePatterns.push(trimmed)
  }
  newPatternInput.value = ''
}

function removePattern(index: number) {
  pixivForm.value.customFilenamePatterns.splice(index, 1)
}

async function runPatternTest() {
  if (!testSamplePath.value.trim()) return
  testingPattern.value = true
  try {
    testResult.value = await post<TestPixivPatternResultDto>('/api/settings/pixiv/test-pattern', {
      sampleFilePath: testSamplePath.value.trim(),
      customPatterns: pixivForm.value.customFilenamePatterns,
    })
  } finally {
    testingPattern.value = false
  }
}

async function startPixivOAuth() {
  authBusy.value = true
  authError.value = ''
  try {
    const res = await post<PixivOAuthStartResponseDto>('/api/pixiv/auth/start')
    oauth.loginUrl = res.loginUrl
    oauth.state = res.state
    oauth.codeInput = ''
  } catch (err: any) {
    authError.value = err?.data?.error || t('import.pixivAuthFailed')
  } finally {
    authBusy.value = false
  }
}

async function exchangePixivOAuthCode() {
  if (!oauth.state || !oauth.codeInput.trim()) return
  authBusy.value = true
  authError.value = ''
  try {
    const res = await post<PixivAuthResultDto>('/api/pixiv/auth/exchange', {
      state: oauth.state,
      codeOrCallbackUrl: oauth.codeInput.trim(),
    })
    lastSavedToken.value = res.refreshToken || ''
    oauth.codeInput = ''
    await loadPixivStatus()
    toast.add({ title: t('import.pixivAuthSavedToast'), color: 'success' })
  } catch (err: any) {
    authError.value = err?.data?.error || t('import.pixivAuthFailed')
  } finally {
    authBusy.value = false
  }
}

async function saveManualPixivToken() {
  if (!manualTokenInput.value.trim()) return
  authBusy.value = true
  authError.value = ''
  try {
    const res = await post<PixivAuthResultDto>('/api/pixiv/auth/token', {
      refreshToken: manualTokenInput.value.trim(),
    })
    lastSavedToken.value = res.refreshToken || ''
    manualTokenInput.value = ''
    await loadPixivStatus()
    toast.add({ title: t('import.pixivAuthSavedToast'), color: 'success' })
  } catch (err: any) {
    authError.value = err?.data?.error || t('import.pixivAuthFailed')
  } finally {
    authBusy.value = false
  }
}

async function clearPixivToken() {
  authBusy.value = true
  authError.value = ''
  try {
    await del('/api/pixiv/auth/token')
    lastSavedToken.value = ''
    await loadPixivStatus()
    toast.add({ title: t('import.pixivTokenClearedToast'), color: 'success' })
  } finally {
    authBusy.value = false
  }
}

async function copyText(text: string) {
  try {
    await navigator.clipboard.writeText(text)
    toast.add({ title: t('quickView.pathCopied'), color: 'success' })
  } catch {
    toast.add({ title: t('quickView.copyFailed'), color: 'warning' })
  }
}
</script>
