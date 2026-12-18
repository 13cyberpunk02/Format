# Фильтры плоттера на C собираются отдельно, в образ попадают только программы:
# fmt-rtl - растр в HP-GL/2 + HP RTL (основной путь), fmt-thicken - утолщение линий (для печати по IPP)
FROM debian:bookworm-slim AS filters
RUN apt-get update \
 && apt-get install -y --no-install-recommends gcc libc6-dev libcups2-dev \
 && rm -rf /var/lib/apt/lists/*
COPY hpgl/fmt-rtl.c thicken/fmt-thicken.c /src/
RUN gcc -O2 -Wall -Wextra -Werror -o /src/fmt-rtl /src/fmt-rtl.c -lm \
 && gcc -O2 -Wall -Wextra -Werror -o /src/fmt-thicken /src/fmt-thicken.c -lcups

FROM debian:bookworm-slim

RUN apt-get update \
 && apt-get install -y --no-install-recommends \
      cups cups-client cups-filters cups-ipp-utils ghostscript poppler-utils ca-certificates perl \
 && rm -rf /var/lib/apt/lists/*

RUN sed -i 's/Listen localhost:631/Listen 0.0.0.0:631/' /etc/cups/cupsd.conf \
 && sed -i 's/<Location \/>/<Location \/>\n  Allow All/' /etc/cups/cupsd.conf \
 && sed -i 's/<Location \/admin>/<Location \/admin>\n  Allow All/' /etc/cups/cupsd.conf \
 && echo "ServerAlias *" >> /etc/cups/cupsd.conf \
 && echo "DefaultEncryption Never" >> /etc/cups/cupsd.conf

COPY ppd/ /usr/share/cups/model/format/

COPY filters/ /usr/lib/cups/filter/
RUN find /usr/lib/cups/filter -maxdepth 1 \( -name '*.pl' -o -name '*.pm' \) -exec sed -i 's/\r$//' {} + \
 && find /usr/lib/cups/filter -maxdepth 1 -name '*.pl' -exec chmod 755 {} + \
 && find /usr/lib/cups/filter -maxdepth 1 -name '*.pm' -exec chmod 644 {} +

COPY --from=filters /src/fmt-rtl /src/fmt-thicken /usr/lib/cups/filter/
COPY hpgl/fmt-hpgl thicken/fmt-urf /usr/lib/cups/filter/
COPY hpgl/format-plotter.ppd /usr/share/cups/model/format/
RUN sed -i 's/\r$//' /usr/lib/cups/filter/fmt-hpgl /usr/lib/cups/filter/fmt-urf /usr/share/cups/model/format/format-plotter.ppd \
 && chmod 755 /usr/lib/cups/filter/fmt-rtl /usr/lib/cups/filter/fmt-thicken /usr/lib/cups/filter/fmt-hpgl /usr/lib/cups/filter/fmt-urf

COPY entrypoint.sh /entrypoint.sh
RUN sed -i 's/\r$//' /entrypoint.sh && chmod +x /entrypoint.sh

EXPOSE 631
ENTRYPOINT ["/entrypoint.sh"]