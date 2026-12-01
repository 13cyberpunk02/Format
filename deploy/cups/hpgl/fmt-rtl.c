/*
 * fmt-rtl: растр PBM/PPM -> HP-GL/2 с растром HP RTL для плоттера.
 *
 * Зачем: по IPP плоттер Canon TM-300 принимает растр только в 300 dpi, и тонкие линии чертежа
 * в нём пропадают. На языке HP-GL/2 / HP RTL (порт 9100) он печатает 600 dpi - как драйвер Windows.
 *
 * Использование: fmt-rtl <dpi> <поле, пикселей>  < листы  > задание
 * На входе одна или несколько картинок подряд (так их пишет Ghostscript), каждая - отдельный лист:
 *   P4 (pbmraw) - чёрно-белый лист, 1 бит на точку;
 *   P6 (ppmraw) - цветной лист, 24 бита RGB на точку.
 * Каждый лист выводится отдельным заданием HP-GL/2 (от UEL до UEL), чтобы настройки цвета одного
 * листа не перешли на следующий.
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

#define ESC "\x1b"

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
static long plu(long pixels, long dpi)
{
  return (long)(pixels * 25.4 / dpi * 40 + 0.5);
}

int main(int argc, char *argv[])
{
  if (argc != 3)
  {
    fputs("Использование: fmt-rtl <dpi> <поле, пикселей>\n", stderr);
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

  for (;;)
  {
    int c1 = getc(stdin);
    while (c1 != EOF && isspace(c1))
      c1 = getc(stdin);
    if (c1 == EOF)
      break;

    int c2 = getc(stdin);
    if (c1 != 'P' || (c2 != '4' && c2 != '6'))
    {
      fputs("ERROR: fmt-rtl: на входе не PBM P4 и не PPM P6\n", stderr);
      return 1;
    }

    int color = c2 == '6';
    long width = read_number(stdin), height = read_number(stdin);
    if (width <= 0 || height <= 0 || (color && read_number(stdin) != 255))
    {
      fputs("ERROR: fmt-rtl: повреждён заголовок растра\n", stderr);
      return 1;
    }

    long out_width = width - 2 * margin;
    if (out_width <= 0)
    {
      fprintf(stderr, "ERROR: fmt-rtl: лист шириной %ld пикселей уже полей\n", width);
      return 1;
    }

    size_t in_bytes = color ? (size_t)width * 3 : (size_t)(width + 7) / 8;
    size_t out_bytes = color ? (size_t)out_width * 3 : (size_t)(out_width + 7) / 8;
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
    fprintf(stderr, "INFO: fmt-rtl: лист %d, %s, %ldx%ld пикселей, %ld dpi, %.1fx%.1f мм\n", pages,
            color ? "цветной" : "чёрно-белый", out_width, height, dpi,
            out_width * 25.4 / dpi, height * 25.4 / dpi);

    /* Размер листа: длина по рулону, ширина поперёк - ровно по растру */
    printf(ESC "%%-12345X" ESC "E" ESC "%%0BIN;PS%ld,%ld;" ESC "%%0A", plu(height, dpi), plu(out_width, dpi));

    /* Цвет: RGB, прямой цвет по точкам, 8 бит на канал, 255,255,255 - белый. Чёрно-белый лист идёт
       в режиме по умолчанию после ESC E: одна плоскость, 0 - белый, 1 - чёрный. */
    if (color)
      fwrite(ESC "*v6W\x00\x03\x08\x08\x08\x08", 1, 11, stdout);

    printf(ESC "*t%ldR" ESC "*r%ldS" ESC "*r%ldT" ESC "*b2M" ESC "*r1A", dpi, out_width, height);

    for (long y = 0; y < height; y++)
    {
      if (fread(row, 1, in_bytes, stdin) != in_bytes)
      {
        fputs("ERROR: fmt-rtl: растр оборвался\n", stderr);
        return 1;
      }

      size_t used;

      if (color)
      {
        /* Строка передаётся целиком: недостающие точки плоттер дополнил бы нулями, а 0 в RGB - чёрный */
        memcpy(cropped, row + margin * 3, out_bytes);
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

    free(row);
    free(cropped);
    free(packed);
  }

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
