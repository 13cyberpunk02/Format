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

# Оставить очереди только произвольный размер листа, убрав из её PPD стандартные форматы.
#
# Зачем: мы всегда печатаем лист «ширина рулона × нужная длина». Но если такой размер примерно на 1%
# похож на стандартный из списка принтера, растеризатор CUPS молча подменяет его этим стандартным -
# причём может и повернуть. Так лист 914×604 (обычный A1 с запасом 10 мм) превращался в ARCH D 610×914:
# чертёж печатался повёрнутым и не в масштабе 1:1. То же с 914×650 (C1) и 914×1209…1230 (ARCH E).
# Без списка стандартных форматов подменять не на что.
#
# Один формат оставляем - PPD без единого размера недопустим. A4 выбрано потому, что с листом
# шириной в рулон его не спутать.
roll_sizes_only() {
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

  if [ "$(sizes)" -le 1 ]; then
    echo "Очередь $name: стандартные форматы уже убраны"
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
    "$ppd" > "/tmp/$name-roll.ppd"

  if lpadmin -p "$name" -P "/tmp/$name-roll.ppd"; then
    echo "Очередь $name: оставлен только произвольный размер листа (и $keep)"
  else
    echo "Очередь $name: не удалось заменить PPD - возможна подмена размера листа стандартным форматом"
  fi

  rm -f "/tmp/$name-roll.ppd"
}

# Плоттер: очередь, затем - только произвольные размеры (см. выше)
(
  add_queue plotter "$PLOTTER_URI" "${PLOTTER_MODEL:-everywhere}" "${PLOTTER_INFO:-Плоттер}" "$PLOTTER_OPTIONS"
  [ -n "$PLOTTER_URI" ] && roll_sizes_only plotter
) &
add_queue office  "$OFFICE_URI"  "${OFFICE_MODEL:-everywhere}"  "${OFFICE_INFO:-Офисный принтер}" "$OFFICE_OPTIONS" &

wait "$CUPSD_PID"