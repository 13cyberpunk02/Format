import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { provideTaiga } from '@taiga-ui/core';

describe('App', () => {
  beforeEach(async () => {
    // В jsdom нет matchMedia, а Taiga по ней узнаёт тему и ширину экрана
    window.matchMedia ??= ((query: string) => ({
      matches: false,
      media: query,
      onchange: null,
      addEventListener: () => undefined,
      removeEventListener: () => undefined,
      addListener: () => undefined,
      removeListener: () => undefined,
      dispatchEvent: () => false,
    })) as unknown as typeof window.matchMedia;

    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideTaiga()],
    })
      .compileComponents();
  });

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    const app = fixture.componentInstance;
    expect(app).toBeTruthy();
  });
});
