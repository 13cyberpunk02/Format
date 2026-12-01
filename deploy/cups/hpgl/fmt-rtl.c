/*
 * fmt-rtl: чёрно-белый растр PBM (P4) -> HP-GL/2 с растром HP RTL для плоттера.
 *
 * Зачем: по IPP плоттер Canon TM-300 принимает растр только в 300 dpi, и тонкие линии чертежа
 * в нём пропадают. На языке HP-GL/2 / HP RTL (порт 9100) он печатает 600 dpi - как драйвер Windows.
 *
 * Использование: fmt-rtl <dpi> <поле, пикселей>  < страницы.pbm  > задание.rtl
 * На входе одна или несколько картинок P4 подряд (так их пишет Ghostscript с -sDEVICE=pbmraw),
 * каждая - отдельный лист. Слева и справа от каждой строки отрезается <поле> пикселей: плоттер
 * начинает растр от края печатной зоны, а не от края бумаги, и без этого чертёж съехал бы
 * на ширину поля, а правый край не поместился бы в рулон.
 *
 * Формат проверен на плоттере: вход в RTL через ESC%0A (растр от верхнего левого угла печатной
 * зоны), монохромный растр без палитры, сжатие PackBits, размер листа (PS) не задаётся - длину
 * плоттер берёт по растру. С ESC%1A и командой PS плоттер отматывал чистый лист.
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <ctype.h>

#define ESC "\x1b"

/* Число из заголовка PBM; комментарии (#...) пропускаются. -1 - конец входа или ошибка. */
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

  /* Ровно один пробельный символ после высоты отделяет заголовок от данных - он уже прочитан */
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

    size_t j = i + 1;
    /* Повтор из двух байтов не выгоднее литерала - прерываем литерал только перед тремя одинаковыми */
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

  printf(ESC "%%-12345X" ESC "E" ESC "%%0BIN;");

  for (;;)
  {
    int c1 = getc(stdin);
    while (c1 != EOF && isspace(c1))
      c1 = getc(stdin);
    if (c1 == EOF)
      break;

    int c2 = getc(stdin);
    if (c1 != 'P' || c2 != '4')
    {
      fputs("ERROR: fmt-rtl: на входе не PBM P4\n", stderr);
      return 1;
    }

    long width = read_number(stdin), height = read_number(stdin);
    if (width <= 0 || height <= 0)
    {
      fputs("ERROR: fmt-rtl: повреждён заголовок PBM\n", stderr);
      return 1;
    }

    long out_width = width - 2 * margin;
    if (out_width <= 0)
    {
      fprintf(stderr, "ERROR: fmt-rtl: лист шириной %ld пикселей уже полей\n", width);
      return 1;
    }

    size_t in_bytes = (size_t)(width + 7) / 8;
    size_t out_bytes = (size_t)(out_width + 7) / 8;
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
    fprintf(stderr, "INFO: fmt-rtl: лист %d, %ldx%ld пикселей, %ld dpi, %.1fx%.1f мм\n", pages, out_width, height,
            dpi, out_width * 25.4 / dpi, height * 25.4 / dpi);

    printf(ESC "%%0A" ESC "*t%ldR" ESC "*r%ldS" ESC "*r%ldT" ESC "*b2M" ESC "*r1A", dpi, out_width, height);

    for (long y = 0; y < height; y++)
    {
      if (fread(row, 1, in_bytes, stdin) != in_bytes)
      {
        fputs("ERROR: fmt-rtl: растр оборвался\n", stderr);
        return 1;
      }

      crop_bits(row, margin, out_width, cropped);

      /* Пустой хвост строки не передаём: для плоттера это белое */
      size_t used = out_bytes;
      while (used > 0 && cropped[used - 1] == 0)
        used--;

      size_t length = used ? packbits(cropped, used, packed) : 0;
      printf(ESC "*b%zuW", length);
      fwrite(packed, 1, length, stdout);
    }

    printf(ESC "*rC" ESC "%%0BPG;");

    free(row);
    free(cropped);
    free(packed);
  }

  printf(ESC "%%-12345X");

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
