/*
 * fmt-thicken: утолщение тонких линий в растре CUPS на один пиксель.
 *
 * Зачем: плоттер Canon TM-300 по сети принимает только 300 dpi. Тонкая линия чертежа при этом
 * занимает один пиксель (0,085 мм), и такой пунктир плоттер почти не пропечатывает. Драйвер Windows
 * печатает в 600 dpi и тонкие линии видны. Здесь каждая тёмная точка растягивается на один пиксель
 * вправо и вниз: однопиксельная линия становится двухпиксельной (0,17 мм) и печатается уверенно.
 * Толстые линии и текст полнеют на те же 0,085 мм, масштаб и положение не меняются.
 *
 * Фильтр читает растр CUPS со стандартного входа и пишет растр CUPS на стандартный выход.
 * Каждая точка результата - самая тёмная из четырёх: она сама, левая, верхняя и верхняя левая.
 * Берётся точка целиком, а не каждый канал отдельно, поэтому на стыке цветов не появляется чёрная кайма.
 *
 * Поддерживается 8 бит на канал, точки подряд (chunky), RGB или серый, где 255 - белый.
 * Любой другой растр проходит без изменений. Отключить для задания: -o line-thicken=off.
 */
#include <cups/cups.h>
#include <cups/raster.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <strings.h>

/* Яркость точки: чем меньше, тем темнее. Для серого - сам байт, для RGB - сумма с весами. */
static unsigned brightness(const unsigned char *p, unsigned bytes)
{
  return bytes == 1 ? p[0] * 10u : p[0] * 3u + p[1] * 6u + p[2] * 1u;
}

static int supported(const cups_page_header2_t *h)
{
  if (h->cupsBitsPerColor != 8 || h->cupsColorOrder != CUPS_ORDER_CHUNKED)
    return 0;

  switch (h->cupsColorSpace)
  {
    case CUPS_CSPACE_RGB:
    case CUPS_CSPACE_SRGB:
    case CUPS_CSPACE_ADOBERGB:
      return h->cupsBitsPerPixel == 24;
    case CUPS_CSPACE_W:
    case CUPS_CSPACE_SW:
      return h->cupsBitsPerPixel == 8;
    default:
      return 0;
  }
}

static int disabled_by_options(int argc, char *argv[])
{
  cups_option_t *options = NULL;
  int count = argc > 5 ? cupsParseOptions(argv[5], 0, &options) : 0;
  const char *value = cupsGetOption("line-thicken", count, options);
  int off = value && (!strcasecmp(value, "off") || !strcasecmp(value, "false") ||
                      !strcasecmp(value, "no") || !strcmp(value, "0"));
  cupsFreeOptions(count, options);
  return off;
}

int main(int argc, char *argv[])
{
  cups_raster_t *in = cupsRasterOpen(0, CUPS_RASTER_READ);
  cups_raster_t *out = cupsRasterOpen(1, CUPS_RASTER_WRITE);
  cups_page_header2_t header;
  int enabled = !disabled_by_options(argc, argv);
  int pages = 0;

  if (!in || !out)
  {
    fputs("ERROR: fmt-thicken: не удалось открыть растр\n", stderr);
    return 1;
  }

  while (cupsRasterReadHeader2(in, &header))
  {
    unsigned line_bytes = header.cupsBytesPerLine;
    unsigned bytes = header.cupsBitsPerPixel / 8;
    unsigned width = header.cupsWidth;
    int process = enabled && supported(&header) && line_bytes >= width * bytes;
    unsigned char *previous = malloc(line_bytes), *current = malloc(line_bytes), *result = malloc(line_bytes);

    if (!previous || !current || !result)
    {
      fputs("ERROR: fmt-thicken: не хватает памяти\n", stderr);
      return 1;
    }

    pages++;
    fprintf(stderr, "INFO: fmt-thicken: страница %d, %ux%u, %s\n", pages, width, header.cupsHeight,
            process ? "утолщение линий на 1 пиксель" : "без изменений");

    if (!cupsRasterWriteHeader2(out, &header))
    {
      fputs("ERROR: fmt-thicken: не удалось записать заголовок страницы\n", stderr);
      return 1;
    }

    /* Строка «выше первой» - белая */
    memset(previous, 255, line_bytes);

    for (unsigned y = 0; y < header.cupsHeight; y++)
    {
      if (cupsRasterReadPixels(in, current, line_bytes) != line_bytes)
      {
        fputs("ERROR: fmt-thicken: растр оборвался\n", stderr);
        return 1;
      }

      if (!process)
      {
        cupsRasterWritePixels(out, current, line_bytes);
        continue;
      }

      memcpy(result, current, line_bytes);

      for (unsigned x = 0; x < width; x++)
      {
        const unsigned char *candidates[4] = {
          current + x * bytes,
          previous + x * bytes,
          x > 0 ? current + (x - 1) * bytes : NULL,
          x > 0 ? previous + (x - 1) * bytes : NULL,
        };
        const unsigned char *darkest = candidates[0];
        unsigned best = brightness(darkest, bytes);

        for (int i = 1; i < 4; i++)
        {
          if (candidates[i] && brightness(candidates[i], bytes) < best)
          {
            darkest = candidates[i];
            best = brightness(darkest, bytes);
          }
        }

        memcpy(result + x * bytes, darkest, bytes);
      }

      cupsRasterWritePixels(out, result, line_bytes);

      /* Следующей строке «верхней» служит исходная строка, а не уже утолщённая: иначе линии
         расползались бы вниз на всю высоту. */
      unsigned char *swap = previous;
      previous = current;
      current = swap;
    }

    free(previous);
    free(current);
    free(result);
  }

  cupsRasterClose(in);
  cupsRasterClose(out);

  if (pages == 0)
  {
    fputs("ERROR: fmt-thicken: во входном растре нет страниц\n", stderr);
    return 1;
  }

  return 0;
}
