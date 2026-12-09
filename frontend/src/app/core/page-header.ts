import { Service, computed, effect, inject, signal } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { t } from './i18n/i18n';

type Text = () => string;

/**
 * Текст шапки текущего экрана. Каждый экран задаёт его сам - функциями, которые читают словарь t(),
 * чтобы шапка и заголовок вкладки менялись вместе с языком.
 */
@Service()
export class PageHeader {
  private readonly documentTitle = inject(Title);

  private readonly crumbText = signal<Text>(() => '');
  private readonly titleText = signal<Text>(() => '');

  readonly crumb = computed(() => this.crumbText()());
  readonly title = computed(() => this.titleText()());
  readonly icon = signal<string | null>(null);

  constructor() {
    effect(() => {
      const title = this.title();
      const app = t().app.name;
      this.documentTitle.setTitle(title ? `${title} · ${app}` : app);
    });
  }

  set(crumb: Text, title: Text, icon: string | null = null): void {
    this.crumbText.set(crumb);
    this.titleText.set(title);
    this.icon.set(icon);
  }
}
