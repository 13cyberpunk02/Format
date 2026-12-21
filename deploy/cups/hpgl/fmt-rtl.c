/*
 * fmt-rtl: растр PBM/PPM -> HP-GL/2 с растром HP RTL для плоттера.
 *
 * Зачем: по IPP плоттер Canon TM-300 принимает растр только в 300 dpi, и тонкие линии чертежа
 * в нём пропадают. На языке HP-GL/2 / HP RTL (порт 9100) он печатает 600 dpi - как драйвер Windows.
 *
 * Два режима.
 *
 *   fmt-rtl scan  < листы в PPM  > описание листов
 *     Быстрый просмотр листов в низком разрешении: для каждого листа строка
 *       mono                     - на листе только чёрное, белое и серое;
 *       palette RRGGBB RRGGBB... - цветной, и цветов (кроме белого) не больше 255;
 *       rgb                      - цветной, цветов больше (фото, цветной скан).
 *
 *   fmt-rtl <dpi> <поле, пикселей> [описание листов]  < листы  > задание
 *     На входе одна или несколько картинок подряд (так их пишет Ghostscript), каждая - отдельный лист:
 *       P4 (pbmraw) - чёрно-белый лист, 1 бит на точку;
 *       P5 (pgmraw) - лист в оттенках серого (чёрно-белая печать по выбору пользователя): точки
 *                     передаются номерами из палитры 256 оттенков серого, 1 байт на точку;
 *       P6 (ppmraw) - цветной лист. Если в описании для него есть палитра, точки передаются номерами
 *                     цветов палитры (1 байт на точку), иначе - полным RGB (3 байта на точку).
 *     Каждый лист выводится отдельным заданием HP-GL/2 (от UEL до UEL), чтобы настройки цвета одного
 *     листа не перешли на следующий.
 *
 * Палитра нужна для скорости: полный RGB в 600 dpi плоттер разбирает медленнее, чем печатает, и на
 * больших цветных листах каретка начинала останавливаться. С палитрой данных втрое меньше, а белый -
 * это номер 0, поэтому пустой хвост строки, как и в чёрно-белом листе, не передаётся. Цвет, которого
 * не было при просмотре в низком разрешении, заменяется ближайшим из палитры.
 *
 * Усиление цвета: переменная окружения FMT_COLOR_GAMMA (по умолчанию 1 - без изменений). Каждый канал
 * цвета пересчитывается как 255 * (v / 255) ^ гамма: при гамме больше 1 светлые и средние тона темнеют
 * и становятся насыщеннее, а белый и чёрный не меняются. Нужно потому, что в быстром режиме плоттер
 * кладёт мало чернил, и цвет на бумаге выходит бледным. Для палитры пересчитываются только её цвета,
 * для полного RGB - каждая точка. Чёрно-белые листы (1 бит) не затрагиваются.
 *
 * Гамма не трогает каналы со значением 0 и 255, поэтому чистые красный, синий, пурпурный от неё не
 * темнеют. Для них FMT_COLOR_DARKEN (0 - 0.6, по умолчанию 0): после гаммы цвет умножается на
 * 1 - затемнение * насыщенность, где насыщенность = (max - min) / max. Серые и белый (насыщенность 0)
 * не меняются, чистые цвета темнеют сильнее всего.
 *
 * Слева и справа от каждой строки отрезается <поле> пикселей: плоттер начинает растр от края
 * печатной зоны, а не от края бумаги, и без этого чертёж съехал бы на ширину поля, а правый край
 * не поместился бы в рулон.
 *
 * Проверено на плоттере: вход в RTL через ESC%0A (растр от верхнего левого угла печатной зоны),
 * сжатие PackBits, цвет 24 бита RGB (ESC*v6W). Без команды PS плоттер после листа отматывал
 * пустую бумагу, поэтому размер листа (PS) задаётся ровно по растру. С ESC%1A растр уходил
 * за пределы листа, и плоттер отрезал чистую бумагу.
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <ctype.h>
#include <stdint.h>
#include <math.h>

#define ESC "\x1b"
#define PALETTE_SIZE 256
#define NO_INDEX 0xFFFF

/* Число из заголовка PBM/PPM; комментарии (#...) пропускаются. -1 - конец входа или ошибка. */
static long read_number(FILE *in)
{
  int c;
  long value = 0;

  for (;;)
  {
    c = getc(in);
    if (c == '#')
      while (c != '\n' && c != EOF)
        c = getc(in);
    if (c == EOF)
      return -1;
    if (!isspace(c))
      break;
  }

  if (!isdigit(c))
    return -1;

  while (isdigit(c))
  {
    value = value * 10 + (c - '0');
    c = getc(in);
  }

  /* Один пробельный символ после числа уже прочитан - для последнего числа это граница данных */
  return value;
}

/* Заголовок следующего листа: 4 (PBM), 5 (PGM) или 6 (PPM), 0 - вход кончился, -1 - ошибка */
static int read_header(long *width, long *height)
{
  int c1 = getc(stdin);
  while (c1 != EOF && isspace(c1))
    c1 = getc(stdin);
  if (c1 == EOF)
    return 0;

  int c2 = getc(stdin);
  if (c1 != 'P' || (c2 != '4' && c2 != '5' && c2 != '6'))
  {
    fputs("ERROR: fmt-rtl: на входе не PBM P4, не PGM P5 и не PPM P6\n", stderr);
    return -1;
  }

  *width = read_number(stdin);
  *height = read_number(stdin);
  if (*width <= 0 || *height <= 0 || (c2 != '4' && read_number(stdin) != 255))
  {
    fputs("ERROR: fmt-rtl: повреждён заголовок растра\n", stderr);
    return -1;
  }

  return c2 - '0';
}

/* Сжатие строки PackBits (режим 2 в HP RTL). Возвращает длину результата. */
static size_t packbits(const unsigned char *row, size_t length, unsigned char *out)
{
  size_t i = 0, o = 0;

  while (i < length)
  {
    size_t run = 1;
    while (i + run < length && run < 128 && row[i + run] == row[i])
      run++;

    if (run > 1)
    {
      out[o++] = (unsigned char)(257 - run);
      out[o++] = row[i];
      i += run;
      continue;
    }

    /* Повтор из двух байтов не выгоднее литерала - прерываем литерал только перед тремя одинаковыми */
    size_t j = i + 1;
    while (j < length && j - i < 128 && !(j + 2 < length && row[j] == row[j + 1] && row[j] == row[j + 2]))
      j++;

    out[o++] = (unsigned char)(j - i - 1);
    memcpy(out + o, row + i, j - i);
    o += j - i;
    i = j;
  }

  return o;
}

/* Взять из строки биты [from, from + width) и записать их с начала out; хвост последнего байта - нули. */
static void crop_bits(const unsigned char *row, long from, long width, unsigned char *out)
{
  long bytes = (width + 7) / 8;
  int shift = (int)(from % 8);
  const unsigned char *src = row + from / 8;

  for (long i = 0; i < bytes; i++)
  {
    unsigned value = (unsigned)src[i] << 8 | (shift ? src[i + 1] : 0);
    out[i] = (unsigned char)(value >> (8 - shift));
  }

  if (width % 8)
    out[bytes - 1] &= (unsigned char)(0xFF << (8 - width % 8));
}

/* Плоттерные единицы HP-GL/2: 40 на миллиметр */
/* Усиление цвета (см. FMT_COLOR_GAMMA в начале файла): таблица значение канала -> новое значение */
static unsigned char tone[256];
static int tone_on;
static double darken;

static void init_tone(void)
{
  const char *value = getenv("FMT_COLOR_GAMMA");
  double gamma = value && *value ? atof(value) : 1.0;

  if (!(gamma >= 0.25 && gamma <= 4.0))
  {
    fprintf(stderr, "WARNING: fmt-rtl: FMT_COLOR_GAMMA=%s вне 0.25-4, цвет не меняется\n", value);
    gamma = 1.0;
  }

  tone_on = fabs(gamma - 1.0) > 0.001;
  for (int i = 0; i < 256; i++)
    tone[i] = (unsigned char)(255.0 * pow(i / 255.0, gamma) + 0.5);

  value = getenv("FMT_COLOR_DARKEN");
  darken = value && *value ? atof(value) : 0.0;
  if (!(darken >= 0.0 && darken <= 0.6))
  {
    fprintf(stderr, "WARNING: fmt-rtl: FMT_COLOR_DARKEN=%s вне 0-0.6, не затемняем\n", value);
    darken = 0.0;
  }
  if (darken < 0.001)
    darken = 0.0;
  else
    tone_on = 1;

  if (tone_on)
    fprintf(stderr, "INFO: fmt-rtl: усиление цвета, гамма %.2f, затемнение %.2f\n", gamma, darken);
}

/* Гамма и затемнение насыщенных цветов для одной точки */
static void tone_pixel(unsigned char *p)
{
  unsigned r = tone[p[0]], g = tone[p[1]], b = tone[p[2]];

  if (darken > 0.0)
  {
    unsigned hi = r > g ? (r > b ? r : b) : (g > b ? g : b);
    unsigned lo = r < g ? (r < b ? r : b) : (g < b ? g : b);
    if (hi > 0 && hi != lo)
    {
      double k = 1.0 - darken * (double)(hi - lo) / hi;
      r = (unsigned)(r * k + 0.5);
      g = (unsigned)(g * k + 0.5);
      b = (unsigned)(b * k + 0.5);
    }
  }
  p[0] = (unsigned char)r;
  p[1] = (unsigned char)g;
  p[2] = (unsigned char)b;
}

static uint32_t toned(uint32_t rgb)
{
  unsigned char p[3] = { (unsigned char)(rgb >> 16), (unsigned char)(rgb >> 8), (unsigned char)rgb };
  tone_pixel(p);
  return (uint32_t)p[0] << 16 | (uint32_t)p[1] << 8 | p[2];
}

static long plu(long pixels, long dpi)
{
  return (long)(pixels * 25.4 / dpi * 40 + 0.5);
}

/* ---------- Режим scan ---------- */

static int scan(void)
{
  /* Какие цвета уже встречались: по биту на каждый из 2^24 цветов */
  unsigned char *seen = malloc(1 << 21);
  uint32_t colors[PALETTE_SIZE];
  unsigned char *row = NULL;
  size_t row_size = 0;
  long width, height;
  int kind, pages = 0;

  if (!seen)
  {
    fputs("ERROR: fmt-rtl: не хватает памяти\n", stderr);
    return 1;
  }

  while ((kind = read_header(&width, &height)) > 0)
  {
    if (kind != 6)
    {
      fputs("ERROR: fmt-rtl: для просмотра нужен PPM P6\n", stderr);
      return 1;
    }

    size_t bytes = (size_t)width * 3;
    if (bytes > row_size)
    {
      free(row);
      row = malloc(bytes);
      row_size = bytes;
      if (!row)
      {
        fputs("ERROR: fmt-rtl: не хватает памяти\n", stderr);
        return 1;
      }
    }

    memset(seen, 0, 1 << 21);
    int count = 0, color = 0, overflow = 0;

    for (long y = 0; y < height; y++)
    {
      if (fread(row, 1, bytes, stdin) != bytes)
      {
        fputs("ERROR: fmt-rtl: растр оборвался\n", stderr);
        return 1;
      }

      for (size_t i = 0; i < bytes; i += 3)
      {
        uint32_t rgb = (uint32_t)row[i] << 16 | (uint32_t)row[i + 1] << 8 | row[i + 2];
        if (rgb == 0xFFFFFF || seen[rgb >> 3] & (1 << (rgb & 7)))
          continue;

        seen[rgb >> 3] |= (unsigned char)(1 << (rgb & 7));
        if (row[i] != row[i + 1] || row[i + 1] != row[i + 2])
          color = 1;
        if (count < PALETTE_SIZE - 1)
          colors[count++] = rgb;
        else
          overflow = 1;
      }
    }

    pages++;
    if (!color)
      puts("mono");
    else if (overflow)
      puts("rgb");
    else
    {
      fputs("palette", stdout);
      for (int i = 0; i < count; i++)
        printf(" %06X", (unsigned)colors[i]);
      putchar('\n');
    }
  }

  free(row);
  free(seen);

  if (kind < 0)
    return 1;
  if (pages == 0)
  {
    fputs("ERROR: fmt-rtl: во входе нет ни одного листа\n", stderr);
    return 1;
  }

  return fflush(stdout) != 0 || ferror(stdout);
}

/* ---------- Палитра листа ---------- */

typedef struct
{
  int count;                 /* цветов в палитре, номер 0 - белый */
  uint32_t rgb[PALETTE_SIZE];
  uint16_t *lookup;          /* цвет -> номер в палитре, NO_INDEX - ещё не искали */
} palette_t;

/* Палитра из строки описания листа "palette RRGGBB ..." */
static int parse_palette(const char *line, palette_t *palette)
{
  palette->count = 1;
  palette->rgb[0] = 0xFFFFFF;

  const char *p = line + 7;
  char *end;
  while (palette->count < PALETTE_SIZE)
  {
    unsigned long value = strtoul(p, &end, 16);
    if (end == p)
      break;
    palette->rgb[palette->count++] = (uint32_t)value & 0xFFFFFF;
    p = end;
  }

  for (long i = 0; i < 1 << 24; i++)
    palette->lookup[i] = NO_INDEX;
  for (int i = 0; i < palette->count; i++)
    palette->lookup[palette->rgb[i]] = (uint16_t)i;

  return 1;
}

/* Номер цвета в палитре; цвет не из палитры заменяется ближайшим и запоминается */
static unsigned char palette_index(palette_t *palette, uint32_t rgb, long *replaced)
{
  uint16_t index = palette->lookup[rgb];
  if (index != NO_INDEX)
    return (unsigned char)index;

  int r = rgb >> 16, g = (rgb >> 8) & 0xFF, b = rgb & 0xFF;
  long best = -1;
  for (int i = 0; i < palette->count; i++)
  {
    int dr = r - (int)(palette->rgb[i] >> 16), dg = g - (int)((palette->rgb[i] >> 8) & 0xFF),
        db = b - (int)(palette->rgb[i] & 0xFF);
    long distance = (long)dr * dr + (long)dg * dg + (long)db * db;
    if (best < 0 || distance < best)
    {
      best = distance;
      index = (uint16_t)i;
    }
  }

  palette->lookup[rgb] = index;
  (*replaced)++;
  return (unsigned char)index;
}

/* ---------- Режим печати ---------- */

int main(int argc, char *argv[])
{
  if (argc == 2 && strcmp(argv[1], "scan") == 0)
    return scan();

  if (argc != 3 && argc != 4)
  {
    fputs("Использование: fmt-rtl scan | fmt-rtl <dpi> <поле, пикселей> [описание листов]\n", stderr);
    return 2;
  }

  long dpi = atol(argv[1]);
  long margin = atol(argv[2]);
  int pages = 0;

  if (dpi <= 0 || margin < 0)
  {
    fputs("ERROR: fmt-rtl: неверные dpi или поле\n", stderr);
    return 2;
  }

  FILE *description = NULL;
  if (argc == 4 && !(description = fopen(argv[3], "r")))
  {
    fprintf(stderr, "ERROR: fmt-rtl: не открыть описание листов %s\n", argv[3]);
    return 1;
  }

  init_tone();

  palette_t palette = { 0 };
  static char line[PALETTE_SIZE * 7 + 64];
  long width, height;
  int kind;

  while ((kind = read_header(&width, &height)) > 0)
  {
    int color = kind == 6, gray = kind == 5, indexed = gray;

    /* Строка описания этого листа (у чёрно-белых тоже есть строка - пропускаем её) */
    if (description && fgets(line, sizeof line, description) && color && strncmp(line, "palette", 7) == 0)
    {
      /* Таблица цвет -> номер: 2^24 элементов по 2 байта, 32 МБ, одна на все листы */
      if (!palette.lookup && !(palette.lookup = malloc(sizeof(uint16_t) << 24)))
      {
        fputs("ERROR: fmt-rtl: не хватает памяти\n", stderr);
        return 1;
      }
      indexed = parse_palette(line, &palette);
    }

    long out_width = width - 2 * margin;
    if (out_width <= 0)
    {
      fprintf(stderr, "ERROR: fmt-rtl: лист шириной %ld пикселей уже полей\n", width);
      return 1;
    }

    /* Серый лист - палитра из 256 оттенков: номер i - серый 255 - i, белый - номер 0 */
    if (gray)
    {
      palette.count = PALETTE_SIZE;
      for (int i = 0; i < PALETTE_SIZE; i++)
        palette.rgb[i] = (uint32_t)(255 - i) * 0x010101;
    }

    size_t in_bytes = color ? (size_t)width * 3 : gray ? (size_t)width : (size_t)(width + 7) / 8;
    size_t out_bytes = indexed ? (size_t)out_width : color ? (size_t)out_width * 3 : (size_t)(out_width + 7) / 8;
    /* +1: crop_bits читает байт за концом нужного участка */
    unsigned char *row = calloc(in_bytes + 1, 1);
    unsigned char *cropped = malloc(out_bytes);
    /* Худший случай PackBits - один служебный байт на каждые 128 байтов литерала; ×2 - с запасом */
    unsigned char *packed = malloc(out_bytes * 2 + 2);

    if (!row || !cropped || !packed)
    {
      fputs("ERROR: fmt-rtl: не хватает памяти\n", stderr);
      return 1;
    }

    pages++;
    if (gray)
      fprintf(stderr, "INFO: fmt-rtl: лист %d, оттенки серого", pages);
    else if (indexed)
      fprintf(stderr, "INFO: fmt-rtl: лист %d, цветной, палитра %d цветов", pages, palette.count);
    else
      fprintf(stderr, "INFO: fmt-rtl: лист %d, %s", pages, color ? "цветной, RGB" : "чёрно-белый");
    fprintf(stderr, ", %ldx%ld пикселей, %ld dpi, %.1fx%.1f мм\n", out_width, height, dpi,
            out_width * 25.4 / dpi, height * 25.4 / dpi);

    /* Размер листа: длина по рулону, ширина поперёк - ровно по растру */
    printf(ESC "%%-12345X" ESC "E" ESC "%%0BIN;PS%ld,%ld;" ESC "%%0A", plu(height, dpi), plu(out_width, dpi));

    /* Цвет: RGB, 8 бит на канал, 255,255,255 - белый. Полный цвет - прямой цвет по точкам (режим 3);
       палитра - номер цвета на точку (режим 1), цвета палитры задаются до начала растра.
       Чёрно-белый лист идёт в режиме по умолчанию после ESC E: одна плоскость, 0 - белый, 1 - чёрный. */
    if (indexed)
    {
      fwrite(ESC "*v6W\x00\x01\x08\x08\x08\x08", 1, 11, stdout);
      for (int i = 0; i < palette.count; i++)
      {
        /* Точки ищутся по исходным цветам, плоттеру уходят усиленные */
        uint32_t rgb = toned(palette.rgb[i]);
        printf(ESC "*v%ua%ub%uc%dI", (unsigned)(rgb >> 16), (unsigned)((rgb >> 8) & 0xFF), (unsigned)(rgb & 0xFF), i);
      }
    }
    else if (color)
      fwrite(ESC "*v6W\x00\x03\x08\x08\x08\x08", 1, 11, stdout);

    printf(ESC "*t%ldR" ESC "*r%ldS" ESC "*r%ldT" ESC "*b2M" ESC "*r1A", dpi, out_width, height);

    long replaced = 0;

    for (long y = 0; y < height; y++)
    {
      if (fread(row, 1, in_bytes, stdin) != in_bytes)
      {
        fputs("ERROR: fmt-rtl: растр оборвался\n", stderr);
        return 1;
      }

      size_t used;

      if (gray)
      {
        const unsigned char *src = row + margin;
        for (long x = 0; x < out_width; x++)
          cropped[x] = (unsigned char)(255 - src[x]);

        used = out_bytes;
        while (used > 0 && cropped[used - 1] == 0)
          used--;
      }
      else if (indexed)
      {
        const unsigned char *src = row + margin * 3;
        for (long x = 0; x < out_width; x++, src += 3)
          cropped[x] = palette_index(&palette, (uint32_t)src[0] << 16 | (uint32_t)src[1] << 8 | src[2], &replaced);

        /* Белый - номер 0, пустой хвост строки не передаём */
        used = out_bytes;
        while (used > 0 && cropped[used - 1] == 0)
          used--;
      }
      else if (color)
      {
        /* Строка передаётся целиком: недостающие точки плоттер дополнил бы нулями, а 0 в RGB - чёрный */
        memcpy(cropped, row + margin * 3, out_bytes);
        if (tone_on)
          for (size_t i = 0; i + 2 < out_bytes; i += 3)
            tone_pixel(cropped + i);
        used = out_bytes;
      }
      else
      {
        crop_bits(row, margin, out_width, cropped);

        /* Пустой хвост строки не передаём: для чёрно-белого растра нули - это белое */
        used = out_bytes;
        while (used > 0 && cropped[used - 1] == 0)
          used--;
      }

      size_t length = used ? packbits(cropped, used, packed) : 0;
      printf(ESC "*b%zuW", length);
      fwrite(packed, 1, length, stdout);
    }

    printf(ESC "*rC" ESC "%%0BPG;" ESC "%%-12345X");

    if (replaced)
      fprintf(stderr, "INFO: fmt-rtl: лист %d, %ld цветов не было в палитре, взяты ближайшие\n", pages, replaced);

    free(row);
    free(cropped);
    free(packed);
  }

  if (description)
    fclose(description);
  free(palette.lookup);

  if (kind < 0)
    return 1;

  if (fflush(stdout) != 0 || ferror(stdout))
  {
    fputs("ERROR: fmt-rtl: не удалось записать результат\n", stderr);
    return 1;
  }

  if (pages == 0)
  {
    fputs("ERROR: fmt-rtl: во входе нет ни одного листа\n", stderr);
    return 1;
  }

  return 0;
}
