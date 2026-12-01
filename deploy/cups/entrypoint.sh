#!/bin/sh
set -e

/usr/sbin/cupsd -f &
CUPSD_PID=$!
trap 'kill -TERM "$CUPSD_PID"' TERM INT

until lpstat -r >/dev/null 2>&1; do sleep 1; done

# Создать очередь: имя, адрес устройства, модель (everywhere или путь к PPD), описание,
# и опции очереди через пробел (например, установленное оборудование МФУ).
add_queue() {
  name="$1"
  uri="$2"
  model="$3"
  info="$4"
  options="$5"

  if [ -z "$uri" ]; then
    echo "Очередь $name: адрес не задан, пропускаем"
    return
  fi

  queue_created=no
  while ! lpstat -p "$name" >/dev/null 2>&1; do
    if [ "$model" = "everywhere" ]; then
      lpadmin -p "$name" -E -v "$uri" -m everywhere -D "$info" && queue_created=yes && break
    else
      lpadmin -p "$name" -E -v "$uri" -P "$model" -D "$info" && queue_created=yes && break
    fi
    echo "Очередь $name: принтер $uri недоступен, повторим через 30 секунд"
    sleep 30
  done

  for option in $options; do
    lpadmin -p "$name" -o "$option"
    echo "Очередь $name: $option"
  done

  echo "Очередь $name готова ($uri)"
}

# Настроить PPD очереди плоттера - только для печати по IPP (PLOTTER_MODEL=everywhere), в режиме HP-GL/2
# PPD свой и настраивать нечего. Делается после создания очереди и при каждом запуске контейнера.
#
# 1. Оставить только произвольный размер листа, убрав стандартные форматы.
#
# Зачем: мы всегда печатаем лист «ширина рулона × нужная длина». Но если такой размер примерно на 1%
# похож на стандартный из списка принтера, растеризатор CUPS молча подменяет его этим стандартным -
# причём может и повернуть. Так лист 914×604 (обычный A1 с запасом 10 мм) превращался в ARCH D 610×914:
# чертёж печатался повёрнутым и не в масштабе 1:1. То же с 914×650 (C1) и 914×1209…1230 (ARCH E).
# Без списка стандартных форматов подменять не на что.
#
# Один формат оставляем - PPD без единого размера недопустим. A4 выбрано потому, что с листом
# шириной в рулон его не спутать.
#
# 2. Вставить в цепочку фильтров утолщение тонких линий (deploy/cups/thicken).
#
# Зачем: по сети плоттер принимает только 300 dpi, и тонкая линия чертежа занимает один пиксель
# (0,085 мм). Такой пунктир плоттер не пропечатывает. После утолщения на пиксель он виден.
tune_plotter_ppd() {
  name="$1"
  ppd="/etc/cups/ppd/$name.ppd"

  sizes() { grep -c '^\*PageSize ' "$ppd" 2>/dev/null || echo 0; }

  # Для только что созданной очереди CUPS пишет PPD не сразу, а через несколько секунд - причём
  # поверх старого файла, если он остался от прошлого запуска. Поэтому ждём именно свежий PPD,
  # с полным списком форматов.
  if [ "$queue_created" = yes ]; then
    waited=0
    while [ "$(sizes)" -le 1 ] && [ "$waited" -lt 90 ]; do
      sleep 1
      waited=$((waited + 1))
    done
  fi

  if [ ! -s "$ppd" ]; then
    echo "Очередь $name: PPD не появился - возможна подмена размера листа стандартным форматом"
    return
  fi

  thicken_line='*cupsFilter2: "application/vnd.cups-raster image/urf 100 fmt-urf"'

  if [ "$(sizes)" -le 1 ] && grep -qF "$thicken_line" "$ppd"; then
    echo "Очередь $name: PPD уже настроен"
    return
  fi

  keep=A4
  grep -q "^\*PageSize $keep[/:]" "$ppd" || keep="$(sed -n 's/^\*DefaultPageSize: *//p' "$ppd" | head -n 1)"

  # Заодно меняем имя драйвера: иначе CUPS считает PPD своим автоматическим и может пересоздать его
  sed -E \
    -e "/^\*(PageSize|PageRegion|ImageableArea|PaperDimension) /{/^\*[A-Za-z]+ ${keep}(\/[^:]*)?:/!d}" \
    -e "s/^\*(DefaultPageSize|DefaultPageRegion|DefaultImageableArea|DefaultPaperDimension): .*/*\1: ${keep}/" \
    -e 's/^\*PCFileName: .*/*PCFileName: "fmtroll.ppd"/' \
    -e 's/^\*NickName: .*/*NickName: "Format roll plotter, custom sizes only"/' \
    -e "s#^\*cupsFilter2: \"image/urf image/urf [0-9]+ -\"#${thicken_line}#" \
    "$ppd" > "/tmp/$name-roll.ppd"

  if ! grep -qF "$thicken_line" "/tmp/$name-roll.ppd"; then
    echo "Очередь $name: в PPD нет вывода в URF - утолщение тонких линий не подключено"
  fi

  if lpadmin -p "$name" -P "/tmp/$name-roll.ppd"; then
    echo "Очередь $name: настроена - печать листами произвольной длины, тонкие линии утолщаются (офисного принтера не касается)"
  else
    echo "Очередь $name: не удалось заменить PPD - возможны подмена размера листа и пропадание тонких линий"
  fi

  rm -f "/tmp/$name-roll.ppd"
}

# Плоттер. Основной режим - HP-GL/2 через порт 9100 со своим PPD (deploy/cups/hpgl): 600 dpi, настраивать
# ничего не нужно. Запасной - PLOTTER_MODEL=everywhere и адрес ipp://: печать по IPP в 300 dpi, тогда
# PPD очереди настраивается (см. выше).
(
  add_queue plotter "$PLOTTER_URI" "${PLOTTER_MODEL:-everywhere}" "${PLOTTER_INFO:-Плоттер}" "$PLOTTER_OPTIONS"
  if [ -n "$PLOTTER_URI" ] && [ "${PLOTTER_MODEL:-everywhere}" = everywhere ]; then
    tune_plotter_ppd plotter
  fi
) &
add_queue office  "$OFFICE_URI"  "${OFFICE_MODEL:-everywhere}"  "${OFFICE_INFO:-Офисный принтер}" "$OFFICE_OPTIONS" &

wait "$CUPSD_PID"