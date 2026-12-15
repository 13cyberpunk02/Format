import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { PreviewSheet } from '../../core/api/models';
import { t } from '../../core/i18n/i18n';

/** Промежуток между листами на схеме - место линии реза, мм в координатах схемы. */
const GAP = 60;
const ROLL_WIDTH = 914;

@Component({
  selector: 'app-roll-preview',
  templateUrl: './roll-preview.html',
  styleUrl: './roll-preview.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RollPreview {
  readonly sheets = input.required<PreviewSheet[]>();
  readonly selectedId = input<string | null>(null);
  readonly select = output<string>();

  protected readonly rollWidth = ROLL_WIDTH;
  protected readonly t = t;

  /** Каждому листу - отступ сверху; общая высота схемы. */
  protected readonly layout = computed(() => {
    let top = GAP;
    const items = this.sheets().map((sheet) => {
      const item = { sheet, top };
      top += sheet.lengthMm + GAP;
      return item;
    });
    return { items, height: top };
  });
}
