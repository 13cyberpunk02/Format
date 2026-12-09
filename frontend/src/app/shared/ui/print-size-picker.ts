import { Component, computed, inject, input, output, signal } from '@angular/core';
import { FormatsService } from '../../core/formats.service';
import {
  PrintSize,
  customSizeError,
  formatScale,
  isCustom,
  printScale,
  printSizeName,
} from '../print-size';
import { t } from '../../core/i18n/i18n';

/** Ширина печати плоттера: рулон 914 мм без полей по 3 мм. Окончательно проверяет сервер. */
const PRINTABLE_WIDTH_MM = 908;

/**
 * Размер печати листа: «авто» (как определил сервис), формат из каталога или свой размер.
 * Чертёж вписывается в выбранный размер с сохранением пропорций - рядом показан масштаб.
 */
@Component({
  selector: 'app-print-size-picker',
  template: `
    <div class="flex flex-col items-start gap-1.5">
      <div class="flex items-center gap-1.5">
        <select
          #select
          class="max-w-[190px] cursor-pointer rounded-full border border-line-2 bg-surf-1 py-1 pr-2 pl-2.5 text-xs text-ink-2 outline-none hover:bg-surf-hover focus:border-acc-bd-strong"
          [attr.aria-label]="t().printSize.label"
          [title]="t().printSize.hint"
          (change)="choose(select.value); select.value = selectedKey()"
        >
          @if (mixed()) {
            <option value="mixed" disabled [selected]="selectedKey() === 'mixed'">{{ t().printSize.mixed }}</option>
          }
          <option value="auto" [selected]="selectedKey() === 'auto'">
            {{ detected() ? t().printSize.asSheetFormat(detected()) : t().printSize.asSheet }}
          </option>
          @if (customName(); as name) {
            <option value="custom-current" [selected]="selectedKey() === 'custom-current'">{{ t().printSize.custom(name) }}</option>
          }
          <optgroup [label]="t().printSize.office">
            @for (format of officeFormats(); track format.name) {
              <option [value]="'format:' + format.name" [selected]="selectedKey() === 'format:' + format.name">
                {{ t().printSize.format(format.name) }}
              </option>
            }
          </optgroup>
          <optgroup [label]="t().printSize.plotter">
            @for (format of plotterFormats(); track format.name) {
              <option [value]="'format:' + format.name" [selected]="selectedKey() === 'format:' + format.name">
                {{ t().printSize.format(format.name) }}
              </option>
            }
          </optgroup>
          <option value="custom">{{ t().printSize.own }}</option>
        </select>

        @if (scaleLabel(); as label) {
          <span class="chip font-mono" [title]="t().printSize.scale">{{ label }}</span>
        }
      </div>

      @if (editing()) {
        <form
          class="flex flex-wrap items-center gap-1.5 rounded-tile border border-line-3 bg-surf-1 px-2.5 py-2"
          (submit)="$event.preventDefault(); applyCustom(width.valueAsNumber, height.valueAsNumber)"
        >
          <input
            #width
            type="number"
            inputmode="numeric"
            min="50"
            class="w-[72px] rounded-field border border-line-2 bg-surf-2 px-2 py-1 font-mono text-xs outline-none focus:border-acc-bd-strong"
            [attr.aria-label]="t().printSize.width"
            [placeholder]="t().printSize.widthShort"
            [value]="draftWidth()"
          />
          <span class="text-xs text-ink-6">×</span>
          <input
            #height
            type="number"
            inputmode="numeric"
            min="50"
            class="w-[72px] rounded-field border border-line-2 bg-surf-2 px-2 py-1 font-mono text-xs outline-none focus:border-acc-bd-strong"
            [attr.aria-label]="t().printSize.height"
            [placeholder]="t().printSize.heightShort"
            [value]="draftHeight()"
          />
          <span class="text-xs text-ink-6">{{ t().units.mm }}</span>
          <button type="submit" class="rounded-full bg-acc px-2.5 py-1 text-xs font-medium text-on-acc">{{ t().printSize.ok }}</button>
          <button type="button" class="px-1 text-xs text-ink-6 hover:text-ink" (click)="editing.set(false)">{{ t().printSize.cancel }}</button>
          @if (error(); as message) {
            <span class="basis-full text-xs text-warn" role="alert">{{ message }}</span>
          } @else {
            <span class="basis-full text-[11px] text-ink-6">
              {{ t().printSize.plotterHint(printableWidth) }}
            </span>
          }
        </form>
      }
    </div>
  `,
})
export class PrintSizePicker {
  protected readonly t = t;
  private readonly formats = inject(FormatsService);

  /** Выбранный размер; null - авто. */
  readonly value = input.required<PrintSize | null>();
  /** У листов комплекта разные размеры печати - для общего выбора «всем». */
  readonly mixed = input(false);
  /** Формат, который определил сервис, - для подписи «как лист · A1». */
  readonly detected = input<string>('');
  /** Размер листа, мм, - для масштаба. Не задан - масштаб не показывается. */
  readonly widthMm = input<number>();
  readonly heightMm = input<number>();

  readonly valueChange = output<PrintSize | null>();

  protected readonly printableWidth = PRINTABLE_WIDTH_MM;
  protected readonly editing = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly officeFormats = computed(() =>
    this.formats.all().filter((format) => format.printer === 'office' && format.isPrintable),
  );
  protected readonly plotterFormats = computed(() =>
    this.formats.all().filter((format) => format.printer === 'plotter' && format.isPrintable),
  );

  protected readonly selectedKey = computed(() => {
    const value = this.value();
    if (this.mixed()) return 'mixed';
    if (!value) return 'auto';
    return isCustom(value) ? 'custom-current' : `format:${value.format}`;
  });

  protected readonly customName = computed(() => {
    const value = this.value();
    return value && isCustom(value) && !this.mixed() ? printSizeName(value) : null;
  });

  protected readonly scaleLabel = computed(() => {
    const value = this.value();
    const width = this.widthMm();
    const height = this.heightMm();
    if (!value || this.mixed() || !width || !height) return null;
    const scale = printScale(value, width, height, this.formats.byName());
    return scale === null ? null : formatScale(scale);
  });

  /** Подстановка в форму своего размера: текущий свой размер или размер листа. */
  protected readonly draftWidth = computed(() => {
    const value = this.value();
    return value && isCustom(value) ? value.widthMm : Math.round(this.widthMm() ?? 0) || '';
  });
  protected readonly draftHeight = computed(() => {
    const value = this.value();
    return value && isCustom(value) ? value.heightMm : Math.round(this.heightMm() ?? 0) || '';
  });

  protected choose(key: string): void {
    this.error.set(null);

    if (key === 'custom') {
      this.editing.set(true);
      return;
    }

    this.editing.set(false);
    if (key === 'auto') this.valueChange.emit(null);
    else if (key.startsWith('format:')) this.valueChange.emit({ format: key.slice('format:'.length) });
  }

  protected applyCustom(width: number, height: number): void {
    const error = customSizeError(width, height, PRINTABLE_WIDTH_MM);
    this.error.set(error);
    if (error) return;

    this.editing.set(false);
    this.valueChange.emit({ widthMm: Math.round(width), heightMm: Math.round(height) });
  }
}
