<template>
  <Panel
    :title="t('import.init.title')"
    :eyebrow="t('import.init.eyebrow')"
    :description="t('import.init.description')"
  >
    <template #actions>
      <div class="flex flex-wrap items-center gap-2">
        <UBadge
          v-if="displayRun"
          :label="t(`import.init.statuses.${displayRun.status}`)"
          :color="runStatusColor(displayRun.status)"
          variant="soft"
        />
        <UBadge
          v-if="displayRun"
          :label="displayRun.timeZoneId"
          color="neutral"
          variant="outline"
        />
        <UBadge
          v-if="displayRun"
          :label="displayRun.targetRoots?.length ? displayRun.targetRoots.join(', ') : t('import.init.targetRootsAll')"
          color="neutral"
          variant="soft"
        />

        <template v-if="activeRun">
          <UButton
            v-if="activeRun.status === 'paused'"
            :label="t('import.init.resumeBtn')"
            icon="i-heroicons-play"
            color="primary"
            size="sm"
            :loading="acting === 'resume'"
            @click="handleAction('resume')"
          />
          <template v-else>
            <UButton
              v-if="hasTrackPauseOrCooldown"
              :label="t('import.init.clearCooldownBtn')"
              icon="i-heroicons-play"
              color="primary"
              variant="soft"
              size="sm"
              :loading="acting === 'resume'"
              @click="handleAction('resume')"
            />
            <UButton
              :label="t('import.init.pauseBtn')"
              icon="i-heroicons-pause"
              color="neutral"
              variant="outline"
              size="sm"
              :loading="acting === 'pause'"
              @click="handleAction('pause')"
            />
          </template>
          <UButton
            :label="t('import.init.cancelBtn')"
            icon="i-heroicons-stop"
            color="error"
            variant="soft"
            size="sm"
            :loading="acting === 'cancel'"
            @click="handleAction('cancel')"
          />
        </template>

        <UButton
          v-else
          :label="displayRun ? t('import.init.newRunBtn') : t('import.init.startBtn')"
          icon="i-heroicons-rocket-launch"
          color="primary"
          size="sm"
          :disabled="!availableRoots.length"
          @click="openStartModal()"
        />
      </div>
    </template>

    <EmptyState
      v-if="!displayRun && !availableRoots.length"
      icon="i-heroicons-folder-plus"
      :title="t('import.init.noLibrariesTitle')"
      :description="t('import.init.noLibrariesDesc')"
    >
      <template #actions>
        <UButton
          to="/storage"
          :label="t('import.init.goToStorageBtn')"
          icon="i-heroicons-folder-open"
          color="primary"
        />
      </template>
    </EmptyState>

    <EmptyState
      v-else-if="!displayRun"
      icon="i-heroicons-rocket-launch"
      :title="t('import.init.emptyTitle')"
      :description="t('import.init.emptyDesc')"
    >
      <template #actions>
        <UButton
          :label="t('import.init.startBtn')"
          icon="i-heroicons-rocket-launch"
          color="primary"
          @click="openStartModal()"
        />
      </template>
    </EmptyState>

    <div v-else class="space-y-4">
      <UAlert
        v-if="pendingInitRoot && activeRun"
        color="info"
        variant="soft"
        :title="t('import.init.activeRunNewRootTitle')"
        :description="overview?.blocksManualImport
          ? t('import.init.activeRunNewRootBlockedDesc', { root: pendingInitRoot })
          : t('import.init.activeRunNewRootCanImportDesc', { root: pendingInitRoot })"
      >
        <template #actions>
          <div class="flex flex-wrap items-center gap-2">
            <UButton
              v-if="!overview?.blocksManualImport"
              :label="t('import.init.importRootNowBtn', { root: pendingInitRoot })"
              icon="i-heroicons-arrow-up-tray"
              color="primary"
              size="xs"
              :loading="importingRoot"
              @click="importPendingRoot"
            />
            <UButton
              :label="t('common.cancel')"
              color="neutral"
              variant="ghost"
              size="xs"
              @click="pendingInitRoot = null"
            />
          </div>
        </template>
      </UAlert>

      <UAlert
        v-if="displayRun.pauseReason"
        :title="t('import.init.statuses.paused')"
        :description="displayRun.pauseReason"
        color="warning"
        variant="soft"
      />

      <div class="grid gap-3 lg:grid-cols-3">
        <!-- Stage 1: Import -->
        <div class="surface-inset flex flex-col justify-between p-4">
          <div>
            <div class="flex items-center justify-between gap-2">
              <p class="section-label">{{ t('import.init.stageImport') }}</p>
              <UBadge
                :label="!displayRun.runImport
                  ? t('import.init.importSkipped')
                  : displayRun.importCompleted
                    ? t('import.init.importCompleted')
                    : t('import.init.importRunning')"
                :color="!displayRun.runImport ? 'neutral' : displayRun.importCompleted ? 'success' : 'primary'"
                variant="soft"
                size="xs"
              />
            </div>
            <p class="mt-2 text-xs" style="color: var(--app-muted);">
              <template v-if="displayRun.importJobId">
                {{ t('import.jobId') }}: <code class="font-mono">{{ displayRun.importJobId.slice(0, 8) }}</code>
                <span v-if="displayRun.importJobStatus"> · {{ displayRun.importJobStatus }}</span>
              </template>
              <template v-else-if="displayRun.runImport">
                {{ displayRun.importCompleted ? t('import.init.importCompleted') : t('import.init.pending') }}
              </template>
              <template v-else>
                {{ t('import.init.disabledTrack') }}
              </template>
            </p>
          </div>
          <p class="mt-3 text-[11px] tabular-nums" style="color: var(--app-muted);">
            {{ formatDate(displayRun.startedAt || displayRun.createdAt) }}
          </p>
        </div>

        <!-- Track A: ONNX -->
        <div class="surface-inset flex flex-col justify-between p-4">
          <div class="space-y-2.5">
            <div class="flex items-center justify-between gap-2">
              <p class="section-label">{{ t('import.init.stageOnnx') }}</p>
              <UBadge
                v-if="displayRun.autoTag.enabled"
                :label="autoTagWindowLabel"
                :color="displayRun.isInAutoTagWindow ? 'success' : 'neutral'"
                variant="soft"
                size="xs"
              />
              <UBadge v-else :label="t('import.init.disabledTrack')" color="neutral" variant="soft" size="xs" />
            </div>

            <template v-if="displayRun.autoTag.enabled">
              <div class="flex items-baseline justify-between gap-2">
                <span class="font-mono text-lg font-semibold tabular-nums" style="color: var(--app-ink);">
                  {{ onnxDoneCount.toLocaleString() }} / {{ displayRun.autoTag.total.toLocaleString() }}
                </span>
                <span class="font-mono text-xs tabular-nums" style="color: var(--app-muted);">
                  {{ onnxPercent }}%
                </span>
              </div>

              <div class="h-1.5 w-full overflow-hidden rounded-full" style="background: var(--app-border);">
                <div
                  class="h-full rounded-full transition-all duration-300"
                  style="background: var(--app-accent);"
                  :style="{ width: `${onnxPercent}%` }"
                />
              </div>

              <div class="grid grid-cols-2 gap-x-3 gap-y-1 text-[11px] tabular-nums" style="color: var(--app-muted);">
                <span>{{ t('import.init.succeeded') }}: <strong style="color: var(--app-ink);">{{ displayRun.autoTag.succeeded.toLocaleString() }}</strong></span>
                <span>{{ t('import.init.pending') }}: <strong style="color: var(--app-ink);">{{ displayRun.autoTag.pending.toLocaleString() }}</strong></span>
                <span>{{ t('import.init.skipped') }}: {{ displayRun.autoTag.skipped.toLocaleString() }}</span>
                <span>{{ t('import.init.filteredOut') }}: {{ displayRun.autoTag.filteredOut.toLocaleString() }}</span>
                <span v-if="displayRun.autoTag.failed > 0" style="color: var(--app-danger);">
                  {{ t('import.init.failed') }}: <strong>{{ displayRun.autoTag.failed.toLocaleString() }}</strong>
                </span>
              </div>

              <p v-if="displayRun.autoTag.pausedReason" class="text-[11px]" style="color: var(--app-danger);">
                {{ displayRun.autoTag.pausedReason }}
              </p>
              <p v-else-if="displayRun.autoTag.activeJobId" class="text-[11px]" style="color: var(--app-accent);">
                {{ t('import.init.activeJobRunning') }}
              </p>
              <p v-else-if="displayRun.autoTag.nextRunAt && activeRun" class="text-[11px]" style="color: var(--app-muted);">
                {{ t('import.init.nextBatchAt', { time: formatDate(displayRun.autoTag.nextRunAt) }) }}
              </p>
            </template>
          </div>
        </div>

        <!-- Track B: Pixiv -->
        <div class="surface-inset flex flex-col justify-between p-4">
          <div class="space-y-2.5">
            <div class="flex items-center justify-between gap-2">
              <p class="section-label">{{ t('import.init.stagePixiv') }}</p>
              <UBadge
                v-if="displayRun.pixiv.enabled"
                :label="t('import.init.dailyQuota', { used: displayRun.pixivQuotaUsedToday, limit: displayRun.pixivDailyQuota })"
                :color="displayRun.pixivQuotaUsedToday >= displayRun.pixivDailyQuota ? 'warning' : 'neutral'"
                variant="soft"
                size="xs"
              />
              <UBadge v-else :label="t('import.init.disabledTrack')" color="neutral" variant="soft" size="xs" />
            </div>

            <template v-if="displayRun.pixiv.enabled">
              <div class="flex items-baseline justify-between gap-2">
                <span class="font-mono text-lg font-semibold tabular-nums" style="color: var(--app-ink);">
                  {{ pixivDoneCount.toLocaleString() }} / {{ displayRun.pixiv.total.toLocaleString() }}
                </span>
                <span class="font-mono text-xs tabular-nums" style="color: var(--app-muted);">
                  {{ pixivPercent }}%
                </span>
              </div>

              <div class="h-1.5 w-full overflow-hidden rounded-full" style="background: var(--app-border);">
                <div
                  class="h-full rounded-full transition-all duration-300"
                  style="background: var(--app-accent);"
                  :style="{ width: `${pixivPercent}%` }"
                />
              </div>

              <div class="grid grid-cols-2 gap-x-3 gap-y-1 text-[11px] tabular-nums" style="color: var(--app-muted);">
                <span>{{ t('import.init.succeeded') }}: <strong style="color: var(--app-ink);">{{ displayRun.pixiv.succeeded.toLocaleString() }}</strong></span>
                <span>{{ t('import.init.pending') }}: <strong style="color: var(--app-ink);">{{ displayRun.pixiv.pending.toLocaleString() }}</strong></span>
                <span>{{ t('import.init.skipped') }}: {{ displayRun.pixiv.skipped.toLocaleString() }}</span>
                <span>{{ t('import.init.filteredOut') }}: {{ displayRun.pixiv.filteredOut.toLocaleString() }}</span>
                <span v-if="displayRun.pixiv.failed > 0" style="color: var(--app-danger);">
                  {{ t('import.init.failed') }}: <strong>{{ displayRun.pixiv.failed.toLocaleString() }}</strong>
                </span>
              </div>

              <p v-if="displayRun.pixiv.pausedReason" class="text-[11px]" style="color: var(--app-danger);">
                {{ displayRun.pixiv.pausedReason }}
              </p>
              <p v-else-if="displayRun.pixivCooldownUntil && activeRun" class="text-[11px]" style="color: var(--app-danger);">
                {{ t('import.init.cooldownUntil', { time: formatDate(displayRun.pixivCooldownUntil) }) }}
              </p>
              <p v-else-if="displayRun.pixiv.activeJobId" class="text-[11px]" style="color: var(--app-accent);">
                {{ t('import.init.activeJobRunning') }}
              </p>
              <p v-else-if="displayRun.pixiv.nextRunAt && activeRun" class="text-[11px]" style="color: var(--app-muted);">
                {{ t('import.init.nextBatchAt', { time: formatDate(displayRun.pixiv.nextRunAt) }) }}
              </p>
            </template>
          </div>
        </div>
      </div>

      <!-- Failed Items Inspector -->
      <div v-if="totalFailedCount > 0" class="surface-inset p-4 space-y-3">
        <div class="flex flex-wrap items-center justify-between gap-2">
          <div class="flex flex-wrap items-center gap-2">
            <span class="text-sm font-semibold" style="color: var(--app-danger);">
              {{ t('import.init.failedInspectorTitle', { count: totalFailedCount.toLocaleString() }) }}
            </span>
            <div class="flex items-center gap-1">
              <UButton
                label="ONNX"
                size="xs"
                :color="failureTrack === 'onnx' ? 'primary' : 'neutral'"
                :variant="failureTrack === 'onnx' ? 'soft' : 'ghost'"
                @click="switchFailureTrack('onnx')"
              />
              <UButton
                label="Pixiv"
                size="xs"
                :color="failureTrack === 'pixiv' ? 'primary' : 'neutral'"
                :variant="failureTrack === 'pixiv' ? 'soft' : 'ghost'"
                @click="switchFailureTrack('pixiv')"
              />
            </div>
          </div>

          <div class="flex items-center gap-2">
            <UButton
              v-if="displayRun.status !== 'cancelled'"
              :label="t('import.init.retryFailed')"
              icon="i-heroicons-arrow-path"
              color="primary"
              variant="soft"
              size="xs"
              :loading="acting === 'retry'"
              @click="retryTrackFailures"
            />
            <UButton
              :label="failuresOpen ? t('import.init.hideFailures') : t('import.init.showFailures')"
              :icon="failuresOpen ? 'i-heroicons-chevron-up' : 'i-heroicons-chevron-down'"
              color="neutral"
              variant="ghost"
              size="xs"
              @click="toggleFailures"
            />
          </div>
        </div>

        <div v-if="failuresOpen" class="space-y-2">
          <div v-if="loadingFailures" class="space-y-1.5">
            <USkeleton v-for="n in 3" :key="n" class="h-12 rounded-md" />
          </div>
          <p v-else-if="!failureItems.length" class="text-xs" style="color: var(--app-muted);">
            {{ t('import.init.noFailedItems') }}
          </p>
          <div v-else class="divide-y divide-[var(--app-border)]">
            <div
              v-for="item in failureItems"
              :key="item.id"
              class="flex flex-wrap items-start justify-between gap-3 py-2.5 first:pt-0 last:pb-0 text-xs"
            >
              <div class="min-w-0 flex-1 space-y-0.5">
                <div class="flex flex-wrap items-center gap-2">
                  <span class="truncate font-mono font-medium" style="color: var(--app-ink);">
                    {{ item.fileLabel || item.illustrationId }}
                  </span>
                  <UBadge v-if="item.externalId" :label="`PID ${item.externalId}`" color="neutral" variant="outline" size="xs" />
                  <span style="color: var(--app-muted);">{{ t('import.init.attempts', { count: item.attemptCount }) }}</span>
                </div>
                <p class="break-all" style="color: var(--app-danger);">
                  {{ item.errorMessage || '-' }}
                </p>
              </div>
              <UButton
                :to="`/illustrations/${item.illustrationId}`"
                :label="t('import.init.openIllustration')"
                color="neutral"
                variant="ghost"
                size="xs"
              />
            </div>
          </div>

          <div v-if="failureTotalPages > 1" class="flex items-center justify-end gap-2 pt-2">
            <UButton
              icon="i-heroicons-chevron-left"
              color="neutral"
              variant="ghost"
              size="xs"
              :disabled="failurePage <= 1"
              @click="loadFailurePage(failurePage - 1)"
            />
            <span class="font-mono text-xs tabular-nums" style="color: var(--app-muted);">
              {{ failurePage }} / {{ failureTotalPages }}
            </span>
            <UButton
              icon="i-heroicons-chevron-right"
              color="neutral"
              variant="ghost"
              size="xs"
              :disabled="failurePage >= failureTotalPages"
              @click="loadFailurePage(failurePage + 1)"
            />
          </div>
        </div>
      </div>
    </div>

    <!-- Start Initialization Modal -->
    <UModal v-model:open="startModalOpen" :title="t('import.init.modalTitle')" :description="t('import.init.modalDesc')">
      <template #body>
        <div class="space-y-4">
          <div class="space-y-2">
            <p class="section-label">{{ t('import.init.presetLabel') }}</p>
            <div class="grid gap-2 sm:grid-cols-3">
              <button
                type="button"
                class="rounded-lg border px-3 py-2 text-left transition"
                :style="preset === 'safe50k' ? 'border-color: var(--app-accent); background: var(--app-surface-raised);' : 'border-color: var(--app-border); background: var(--app-surface-sub);'"
                @click="applyPreset('safe50k')"
              >
                <span class="block text-xs font-semibold" style="color: var(--app-ink);">{{ t('import.init.presetSafe50k') }}</span>
                <span class="mt-0.5 block text-[11px]" style="color: var(--app-muted);">{{ t('import.init.presetSafe50kDesc') }}</span>
              </button>
              <button
                type="button"
                class="rounded-lg border px-3 py-2 text-left transition"
                :style="preset === 'fastLocal' ? 'border-color: var(--app-accent); background: var(--app-surface-raised);' : 'border-color: var(--app-border); background: var(--app-surface-sub);'"
                @click="applyPreset('fastLocal')"
              >
                <span class="block text-xs font-semibold" style="color: var(--app-ink);">{{ t('import.init.presetFastLocal') }}</span>
                <span class="mt-0.5 block text-[11px]" style="color: var(--app-muted);">{{ t('import.init.presetFastLocalDesc') }}</span>
              </button>
              <button
                type="button"
                class="rounded-lg border px-3 py-2 text-left transition"
                :style="preset === 'custom' ? 'border-color: var(--app-accent); background: var(--app-surface-raised);' : 'border-color: var(--app-border); background: var(--app-surface-sub);'"
                @click="preset = 'custom'"
              >
                <span class="block text-xs font-semibold" style="color: var(--app-ink);">{{ t('import.init.presetCustom') }}</span>
                <span class="mt-0.5 block text-[11px]" style="color: var(--app-muted);">{{ t('import.init.presetCustomDesc') }}</span>
              </button>
            </div>
          </div>

          <div class="surface-inset space-y-3 p-3.5">
            <div class="flex items-center justify-between gap-3">
              <div>
                <p class="text-sm font-medium" style="color: var(--app-ink);">{{ t('import.init.targetRootsLabel') }}</p>
                <p class="text-[11px]" style="color: var(--app-muted);">{{ t('import.init.targetRootsHint') }}</p>
              </div>
              <div class="flex items-center gap-2">
                <span class="text-xs" style="color: var(--app-muted);">{{ t('import.init.targetRootsAll') }}</span>
                <USwitch v-model="form.allRoots" />
              </div>
            </div>

            <div v-if="!form.allRoots && availableRoots.length" class="flex flex-wrap gap-1.5 pt-1">
              <button
                v-for="root in availableRoots"
                :key="root.name"
                type="button"
                class="rounded-md border px-2.5 py-1.5 text-left text-xs transition"
                :style="form.targetRoots.includes(root.name)
                  ? 'border-color: var(--app-accent); background: var(--app-surface-raised); color: var(--app-ink);'
                  : 'border-color: var(--app-border); background: var(--app-surface-sub); color: var(--app-muted);'"
                @click="toggleTargetRoot(root.name)"
              >
                <span class="font-medium">{{ root.displayName || root.name }}</span>
                <span class="ml-1.5 font-mono text-[10px]">({{ root.name }})</span>
              </button>
            </div>
          </div>

          <div class="surface-inset space-y-3 p-3.5">
            <div class="flex items-center justify-between gap-3">
              <span class="text-sm font-medium" style="color: var(--app-ink);">{{ t('import.init.runImportOption') }}</span>
              <USwitch v-model="form.runImport" />
            </div>

            <div class="flex items-center justify-between gap-3">
              <span class="text-sm font-medium" style="color: var(--app-ink);">{{ t('import.init.enableAutoTagOption') }}</span>
              <USwitch v-model="form.enableAutoTag" :disabled="!autoTagReady" />
            </div>

            <div v-if="form.enableAutoTag" class="grid gap-3 pt-1 sm:grid-cols-2">
              <UFormField :label="t('import.init.autoTagBatchSize')">
                <UInput v-model.number="form.autoTagBatchSize" type="number" min="1" max="500" />
              </UFormField>
              <UFormField :label="t('import.init.autoTagIntervalMinutes')">
                <UInput v-model.number="form.autoTagIntervalMinutes" type="number" min="1" max="1440" />
              </UFormField>
              <div class="flex items-center justify-between gap-3 sm:col-span-2">
                <span class="text-xs" style="color: var(--app-ink-2);">{{ t('import.init.autoTagUseWindow') }}</span>
                <USwitch v-model="form.useWindow" />
              </div>
              <template v-if="form.useWindow">
                <UFormField :label="t('import.init.autoTagWindowStartHour')">
                  <UInput v-model.number="form.autoTagWindowStartHour" type="number" min="0" max="23" />
                </UFormField>
                <UFormField :label="t('import.init.autoTagWindowEndHour')">
                  <UInput v-model.number="form.autoTagWindowEndHour" type="number" min="0" max="23" />
                </UFormField>
              </template>
            </div>
          </div>

          <div class="surface-inset space-y-3 p-3.5">
            <div class="flex items-center justify-between gap-3">
              <span class="text-sm font-medium" style="color: var(--app-ink);">{{ t('import.init.enablePixivSyncOption') }}</span>
              <USwitch v-model="form.enablePixivSync" :disabled="!pixivReady" />
            </div>

            <div v-if="form.enablePixivSync" class="grid gap-3 pt-1 sm:grid-cols-2">
              <UFormField :label="t('import.init.pixivBatchSize')">
                <UInput v-model.number="form.pixivBatchSize" type="number" min="1" max="200" />
              </UFormField>
              <UFormField :label="t('import.init.pixivIntervalMinutes')">
                <UInput v-model.number="form.pixivIntervalMinutes" type="number" min="1" max="1440" />
              </UFormField>
              <UFormField :label="t('import.init.pixivDailyQuota')">
                <UInput v-model.number="form.pixivDailyQuota" type="number" min="10" max="5000" />
              </UFormField>
              <UFormField :label="t('import.init.pixivCooldownHours')">
                <UInput v-model.number="form.pixivCooldownHours" type="number" min="1" max="48" />
              </UFormField>
              <div class="flex items-center justify-between gap-3 sm:col-span-2">
                <span class="text-xs" style="color: var(--app-ink-2);">{{ t('import.init.pixivDownloadAvatars') }}</span>
                <USwitch v-model="form.pixivDownloadAuthorAvatars" />
              </div>
            </div>
          </div>

          <div class="surface-inset space-y-3 p-3.5">
            <div class="flex items-center justify-between gap-3">
              <span class="text-xs font-medium" style="color: var(--app-ink);">{{ t('import.init.enableDailyAutomationOnComplete') }}</span>
              <USwitch v-model="form.enableDailyAutomationOnComplete" />
            </div>
            <UFormField :label="t('import.init.timeZoneLabel')">
              <UInput v-model="form.timeZoneId" />
            </UFormField>
          </div>
        </div>
      </template>

      <template #footer>
        <div class="flex justify-end gap-2">
          <UButton :label="t('common.cancel')" color="neutral" variant="ghost" @click="startModalOpen = false" />
          <UButton
            :label="t('import.init.submitStart')"
            icon="i-heroicons-rocket-launch"
            color="primary"
            :loading="acting === 'start'"
            @click="submitStartRun"
          />
        </div>
      </template>
    </UModal>
  </Panel>
</template>

<script setup lang="ts">
import type {
  BackgroundJobDto,
  InitializationItemDto,
  InitializationOverviewDto,
  InitializationRunDto,
  InitializationRunStatus,
  InitializationTrack,
  PagedResult,
  StartInitializationRunRequest,
  StorageRootStatDto,
} from '~/types/api'
import { formatDate } from '~/utils/format'
import { buildQuery } from '~/utils/query'

const props = defineProps<{
  overview: InitializationOverviewDto | null
  roots?: StorageRootStatDto[]
  autoTagReady: boolean
  pixivReady: boolean
}>()

const emit = defineEmits<{
  changed: []
  'job-started': [job: BackgroundJobDto]
}>()

const { t } = useI18n()
const { get, post } = useApi()
const route = useRoute()
const router = useRouter()
const toast = useToast()

const startModalOpen = ref(false)
const consumedInitRoot = ref<string | null>(null)
const pendingInitRoot = ref<string | null>(null)
const importingRoot = ref(false)
const acting = ref<string | null>(null)
const preset = ref<'safe50k' | 'fastLocal' | 'custom'>('safe50k')

const failuresOpen = ref(false)
const failureTrack = ref<InitializationTrack>('pixiv')
const failurePage = ref(1)
const failureTotalPages = ref(0)
const failureItems = ref<InitializationItemDto[]>([])
const loadingFailures = ref(false)

const form = reactive({
  timeZoneId: 'UTC',
  allRoots: true,
  targetRoots: [] as string[],
  runImport: true,
  enableAutoTag: true,
  autoTagBatchSize: 150,
  autoTagIntervalMinutes: 10,
  useWindow: true,
  autoTagWindowStartHour: 1,
  autoTagWindowEndHour: 7,
  enablePixivSync: true,
  pixivBatchSize: 25,
  pixivIntervalMinutes: 15,
  pixivDailyQuota: 800,
  pixivCooldownHours: 6,
  pixivDownloadAuthorAvatars: true,
  enableDailyAutomationOnComplete: true,
})

const activeRun = computed<InitializationRunDto | null>(() => props.overview?.activeRun ?? null)
const displayRun = computed<InitializationRunDto | null>(() => props.overview?.activeRun ?? props.overview?.latestRun ?? null)
const availableRoots = computed(() => (props.roots ?? []).filter(r => r.isConfigured))

function toggleTargetRoot(name: string) {
  const idx = form.targetRoots.indexOf(name)
  if (idx >= 0) {
    form.targetRoots.splice(idx, 1)
  } else {
    form.targetRoots.push(name)
  }
}

watch(
  () => [route.query.initRoot, props.overview] as const,
  ([initRoot, overview]) => {
    if (typeof initRoot !== 'string' || !initRoot.trim()) {
      consumedInitRoot.value = null
      return
    }
    if (!overview) return
    if (consumedInitRoot.value === initRoot) return

    consumedInitRoot.value = initRoot
    const { initRoot: _removed, ...restQuery } = route.query
    void router.replace({ query: restQuery })

    if (!overview.hasActiveRun && !startModalOpen.value) {
      pendingInitRoot.value = null
      openStartModal(initRoot)
    } else if (overview.hasActiveRun) {
      pendingInitRoot.value = initRoot.trim()
    }
  },
  { immediate: true },
)

watch(
  activeRun,
  (run) => {
    if (!run && pendingInitRoot.value && !startModalOpen.value) {
      const root = pendingInitRoot.value
      pendingInitRoot.value = null
      openStartModal(root)
    }
  },
)

async function importPendingRoot() {
  if (!pendingInitRoot.value) return
  const targetRoot = pendingInitRoot.value
  importingRoot.value = true
  try {
    const job = await post<BackgroundJobDto>(`/api/import/run${buildQuery({ targetRoots: [targetRoot] })}`)
    pendingInitRoot.value = null
    toast.add({ title: t('import.init.importRootStartedToast', { root: targetRoot }), color: 'success' })
    emit('job-started', job)
    emit('changed')
  } finally {
    importingRoot.value = false
  }
}

const hasTrackPauseOrCooldown = computed(() => {
  if (!activeRun.value) return false
  return Boolean(
    activeRun.value.autoTag.pausedReason ||
    activeRun.value.pixiv.pausedReason ||
    activeRun.value.pixivCooldownUntil,
  )
})

const onnxDoneCount = computed(() => {
  const track = displayRun.value?.autoTag
  if (!track) return 0
  return track.succeeded + track.skipped + track.failed
})

const onnxPercent = computed(() => {
  const total = displayRun.value?.autoTag.total ?? 0
  if (!total) return 0
  return Math.min(100, Math.round((onnxDoneCount.value / total) * 100))
})

const pixivDoneCount = computed(() => {
  const track = displayRun.value?.pixiv
  if (!track) return 0
  return track.succeeded + track.skipped + track.failed
})

const pixivPercent = computed(() => {
  const total = displayRun.value?.pixiv.total ?? 0
  if (!total) return 0
  return Math.min(100, Math.round((pixivDoneCount.value / total) * 100))
})

const totalFailedCount = computed(() => {
  if (!displayRun.value) return 0
  return displayRun.value.autoTag.failed + displayRun.value.pixiv.failed
})

const autoTagWindowLabel = computed(() => {
  const run = displayRun.value
  if (!run) return ''
  if (run.autoTagWindowStartHour == null || run.autoTagWindowEndHour == null) {
    return t('import.init.alwaysWindow')
  }
  return run.isInAutoTagWindow
    ? t('import.init.inWindow')
    : t('import.init.outsideWindow', { start: run.autoTagWindowStartHour, end: run.autoTagWindowEndHour })
})

function runStatusColor(status: InitializationRunStatus) {
  switch (status) {
    case 'completed':
      return 'success'
    case 'paused':
      return 'warning'
    case 'cancelled':
      return 'neutral'
    default:
      return 'primary'
  }
}

function applyPreset(name: 'safe50k' | 'fastLocal') {
  preset.value = name
  form.runImport = true
  form.enableAutoTag = props.autoTagReady
  form.enablePixivSync = props.pixivReady
  form.pixivDownloadAuthorAvatars = true
  form.enableDailyAutomationOnComplete = true

  if (name === 'safe50k') {
    form.autoTagBatchSize = 150
    form.autoTagIntervalMinutes = 10
    form.useWindow = true
    form.autoTagWindowStartHour = 1
    form.autoTagWindowEndHour = 7
    form.pixivBatchSize = 25
    form.pixivIntervalMinutes = 15
    form.pixivDailyQuota = 800
    form.pixivCooldownHours = 6
  } else {
    form.autoTagBatchSize = 300
    form.autoTagIntervalMinutes = 2
    form.useWindow = false
    form.autoTagWindowStartHour = 0
    form.autoTagWindowEndHour = 23
    form.pixivBatchSize = 30
    form.pixivIntervalMinutes = 10
    form.pixivDailyQuota = 1200
    form.pixivCooldownHours = 4
  }
}

function openStartModal(preselectRoot?: string) {
  try {
    form.timeZoneId = Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC'
  } catch {
    form.timeZoneId = 'UTC'
  }
  applyPreset(preset.value === 'fastLocal' ? 'fastLocal' : 'safe50k')
  if (typeof preselectRoot === 'string' && preselectRoot.trim()) {
    form.allRoots = false
    form.targetRoots = [preselectRoot.trim()]
  } else {
    form.allRoots = true
    form.targetRoots = []
  }
  startModalOpen.value = true
}

async function submitStartRun() {
  acting.value = 'start'
  try {
    const payload: StartInitializationRunRequest = {
      timeZoneId: form.timeZoneId.trim() || 'UTC',
      targetRoots: !form.allRoots && form.targetRoots.length > 0 ? [...form.targetRoots] : null,
      runImport: form.runImport,
      enableAutoTag: form.enableAutoTag,
      autoTagBatchSize: form.autoTagBatchSize,
      autoTagIntervalMinutes: form.autoTagIntervalMinutes,
      autoTagWindowStartHour: form.useWindow ? form.autoTagWindowStartHour : null,
      autoTagWindowEndHour: form.useWindow ? form.autoTagWindowEndHour : null,
      enablePixivSync: form.enablePixivSync,
      pixivBatchSize: form.pixivBatchSize,
      pixivIntervalMinutes: form.pixivIntervalMinutes,
      pixivDailyQuota: form.pixivDailyQuota,
      pixivCooldownHours: form.pixivCooldownHours,
      pixivDownloadAuthorAvatars: form.pixivDownloadAuthorAvatars,
      enableDailyAutomationOnComplete: form.enableDailyAutomationOnComplete,
    }
    await post<InitializationRunDto>('/api/initialization/runs', payload)
    startModalOpen.value = false
    if (route.query.initRoot !== undefined) {
      const { initRoot: _removed, ...restQuery } = route.query
      void router.replace({ query: restQuery })
    }
    toast.add({ title: t('import.init.startedToast'), color: 'success' })
    emit('changed')
  } finally {
    acting.value = null
  }
}

async function handleAction(action: 'pause' | 'resume' | 'cancel') {
  if (!activeRun.value) return
  acting.value = action
  try {
    await post<InitializationRunDto>(`/api/initialization/runs/${activeRun.value.id}/${action}`)
    const toastKey = action === 'pause'
      ? 'import.init.pausedToast'
      : action === 'resume'
        ? 'import.init.resumedToast'
        : 'import.init.cancelledToast'
    toast.add({ title: t(toastKey), color: 'success' })
    emit('changed')
  } finally {
    acting.value = null
  }
}

async function toggleFailures() {
  failuresOpen.value = !failuresOpen.value
  if (failuresOpen.value) {
    if (displayRun.value && displayRun.value.pixiv.failed === 0 && displayRun.value.autoTag.failed > 0) {
      failureTrack.value = 'onnx'
    }
    await loadFailurePage(1)
  }
}

async function switchFailureTrack(track: InitializationTrack) {
  failureTrack.value = track
  if (!failuresOpen.value) {
    failuresOpen.value = true
  }
  await loadFailurePage(1)
}

async function loadFailurePage(page: number) {
  if (!displayRun.value) return
  loadingFailures.value = true
  failurePage.value = page
  try {
    const res = await get<PagedResult<InitializationItemDto>>(
      `/api/initialization/runs/${displayRun.value.id}/items?track=${failureTrack.value}&status=failed&page=${page}&pageSize=20`,
    )
    failureItems.value = res.items
    failureTotalPages.value = res.totalPages
  } finally {
    loadingFailures.value = false
  }
}

async function retryTrackFailures() {
  if (!displayRun.value) return
  acting.value = 'retry'
  try {
    await post<InitializationRunDto>(
      `/api/initialization/runs/${displayRun.value.id}/retry-failed`,
      { track: failureTrack.value },
    )
    toast.add({ title: t('import.init.retriedToast'), color: 'success' })
    emit('changed')
    if (failuresOpen.value) {
      await loadFailurePage(1)
    }
  } finally {
    acting.value = null
  }
}
</script>
