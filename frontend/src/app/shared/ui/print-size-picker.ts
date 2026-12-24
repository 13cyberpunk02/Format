import { ChangeDetectionStrategy, Component, computed, inject, input, output, signal } from '@angular/core';
import { TuiButton, TuiDataList, TuiDropdown, TuiError, TuiHint, TuiInput, TuiTextfield } from '@taiga-ui/core';
import { TuiBadge, TuiChevron } from '@taiga-ui/kit';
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
  imports: [TuiButton, TuiDataList, TuiDropdown, TuiError, TuiHint, TuiInput, TuiTextfield, TuiBadge, TuiChevron],
  changeDetection: ChangeDetectionStrategy.OnPush,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      align-items: flex-start;
      gap: 0.375rem;
    }

    .row {
      display: flex;
      align-items: center;
      gap: 0.375rem;
    }

    .trigger {
      max-inline-size: 13rem;
    }

    .custom {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.375rem;
      padding: 0.5rem;
      border-radius: var(--tui-radius-l);
      background: var(--tui-background-neutral-1);
    }

    .custom tui-textfield {
      inline-size: 5.5rem;
    }

    .hint {
      flex-basis: 100%;
      font: var(--tui-typography-body-xs);
      color: var(--tui-text-secondary);
    }

    .hint tui-error {
      margin: 0;
    }
  `,
  template: `
    <div class="row">
      <button
        tuiButton
        tuiChevron
        type="button"
        size="xs"
        class="trigger"
        [appearance]="needsChoice() ? 'accent' : 'secondary'"
        iconStart="@tui.ruler"
        [tuiHint]="t().printSize.hint"
        [attr.aria-label]="t().printSize.label"
        [tuiDropdown]="menu"
        [(tuiDropdownOpen)]="open"
      >
        <span class="truncate">{{ currentLabel() }}</span>
      </button>

      @if (scaleLabel(); as label) {
        <span tuiBadge size="s" appearance="neutral" class="nums" [tuiHint]="t().printSize.scale">{{ label }}</span>
      }
    </div>

    <ng-template #menu>
      <tui-data-list size="s">
        @if (autoAllowed()) {
          <button tuiOption type="button" (click)="choose('auto')">
            {{ detected() ? t().printSize.asSheetFormat(detected()) : t().printSize.asSheet }}
          </button>
        }
        @if (customName(); as name) {
          <button tuiOption type="button" (click)="choose('custom-current')">{{ t().printSize.custom(name) }}</button>
        }
        <tui-opt-group [label]="t().printSize.office">
          @for (format of officeFormats(); track format.name) {
            <button tuiOption type="button" (click)="choose('format:' + format.name)">{{ t().printSize.format(format.name) }}</button>
          }
        </tui-opt-group>
        <tui-opt-group [label]="t().printSize.plotter">
          @for (format of plotterFormats(); track format.name) {
            <button tuiOption type="button" (click)="choose('format:' + format.name)">{{ t().printSize.format(format.name) }}</button>
          }
        </tui-opt-group>
        <tui-opt-group>
          <button tuiOption type="button" (click)="choose('custom')">{{ t().printSize.own }}</button>
        </tui-opt-group>
      </tui-data-list>
    </ng-template>

    @if (editing()) {
      <form class="custom" (submit.prevent)="applyCustom(width.valueAsNumber, height.valueAsNumber)">
        <tui-textfield tuiTextfieldSize="s" [content]="t().units.mm">
          <input #width tuiInput type="number" inputmode="numeric" min="50" [attr.aria-label]="t().printSize.width" [placeholder]="t().printSize.widthShort" [value]="draftWidth()" />
        </tui-textfield>
        <span>×</span>
        <tui-textfield tuiTextfieldSize="s">
          <input #height tuiInput type="number" inputmode="numeric" min="50" [attr.aria-label]="t().printSize.height" [placeholder]="t().printSize.heightShort" [value]="draftHeight()" />
        </tui-textfield>
        <span class="app-muted">{{ t().units.mm }}</span>
        <button tuiButton type="submit" size="xs">{{ t().printSize.ok }}</button>
        <button tuiButton type="button" size="xs" appearance="flat-grayscale" (click)="editing.set(false)">{{ t().printSize.cancel }}</button>
        <span class="hint">
          @if (error(); as message) {
            <tui-error [error]="message" />
          } @else {
            {{ t().printSize.plotterHint(printableWidth) }}
          }
        </span>
      </form>
    }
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
  /** Можно ли печатать «как лист». false - лист нестандартного размера: размер нужно выбрать. */
  readonly autoAllowed = input(true);

  readonly valueChange = output<PrintSize | null>();

  protected readonly printableWidth = PRINTABLE_WIDTH_MM;
  protected readonly editing = signal(false);
  protected readonly open = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly officeFormats = computed(() =>
    this.formats.all().filter((format) => format.printer === 'office' && format.isPrintable),
  );
  protected readonly plotterFormats = computed(() =>
    this.formats.all().filter((format) => format.printer === 'plotter' && format.isPrintable),
  );

  /** Нестандартный лист без выбранного размера - кнопка выделена, пока размер не выбран. */
  protected readonly needsChoice = computed(() => !this.autoAllowed() && this.selectedKey() === 'auto');

  protected readonly selectedKey = computed(() => {
    const value = this.value();
    if (this.mixed()) return 'mixed';
    if (!value) return 'auto';
    return isCustom(value) ? 'custom-current' : `format:${value.format}`;
  });

  /** Подпись кнопки - что выбрано сейчас. */
  protected readonly currentLabel = computed(() => {
    const key = this.selectedKey();
    if (key === 'mixed') return t().printSize.mixed;
    if (key === 'auto') {
      if (!this.autoAllowed()) return t().printSize.choose;
      return this.detected() ? t().printSize.asSheetFormat(this.detected()) : t().printSize.asSheet;
    }
    if (key === 'custom-current') return t().printSize.custom(this.customName() ?? '');
    return t().printSize.format(key.slice('format:'.length));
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
    this.open.set(false);
    this.error.set(null);

    if (key === 'custom') {
      this.editing.set(true);
      return;
    }

    this.editing.set(false);
    if (key === 'auto') this.valueChange.emit(null);
    else if (key === 'custom-current') return;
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
