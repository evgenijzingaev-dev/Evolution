# Visual Preview: настоящие кадры Unity / URP

> **Описание устарело.** Сцена `WaterPrototype3D` и код съёмки `WaterVisualPreview.cs` удалены в `68da002`,
> а проверка кадров всё ещё ждёт эту сцену. До починки workflow не подтверждает вид игры.
> Вывод сделан по коду, workflow не запускался. Действующий план — в [дорожной карте](ROADMAP.md).

Workflow [Visual Preview](https://github.com/evgenijzingaev-dev/Evolution/actions/workflows/visual-preview.yml)
строит отдельный Linux Mono-плеер сцены `WaterPrototype3D` редактором **6000.6.9f1**.
Затем запускает его с настоящим OpenGL-контекстом, обычным игровым циклом и URP.
Режим `-batchmode` допустим для сборки, но **не используется для игрового рендера**;
`-nographics` при захвате запрещён. Preview-плеер собирается с явным OpenGL Core
и выполнением в фоне: отсутствие фокуса окна Xvfb не должно останавливать игровой цикл.
Существующий IL2CPP workflow не изменён.

## Запуск и результаты

- В Actions → Visual Preview → Run workflow выбрать нужную ветку. GitHub показывает
  `workflow_dispatch` после появления workflow в default branch; до этого можно
  запустить его событием PR.
- Для автоматических запусков поставить собственному PR метку `visual-preview`.
  Workflow учитывает только перечисленные визуальные пути: шейдеры, материалы,
  геометрию, камеру, сцену, настройки рендера и сам сценарий проверки. При изменении
  только биологии или документации тяжёлого запуска нет. Отдельный дешёвый job сравнивает
  предыдущий и новый head именно последнего push: накопленный визуальный diff PR
  не вызывает повторную сборку при последующих невизуальных исправлениях. После снятия метки
  автоматические запуски прекращаются. Draft PR поддерживаются. Fork PR не получают
  секреты и не запускаются на runner проекта.
- В summary запуска и отдельном комментарии PR появится ссылка на artifact.
  Комментарий указывает точный head SHA; снимки относятся к нему, а не к merge commit.
  Ручной запуск публикует ссылку в summary (без привязки к произвольному PR).
- Artifact хранится 14 дней. Содержит пять основных PNG **1920×1080** и `manifest.json`:
  общий океан; клетка крупно; группа на разных глубинах; течения; температура и пища.
  Дополнительный `06-water-only.png` показывает ту же игровую воду со скрытыми организмами.
  Первые три кадра снимаются с RenderTexture игровой URP-камеры без интерфейса.
  Последние два — из полного игрового framebuffer с пространственными слоями и
  существующей русской IMGUI-панелью: видны температура °C, вектор течения и ресурсы.
  Постобработка и данные реальной симуляции сохраняются; изображение не компонуется
  из отдельных слоёв вне Unity.

Сценарий включается только аргументом `-evolution-visual-preview <каталог>`.
Он использует seed 42, временный архив регионов в памяти и после первых 20 тактов
приостанавливает реальную симуляцию. Питание, генетика и физика не подменяются;
камеры выбирают существующие организмы и настоящие ресурсы. При обычном запуске
игры сценарий ничего не делает. Аудиомодуль сохранён; добавлены встроенные модули
`imageconversion` и `screencapture` для PNG из RenderTexture и игрового framebuffer. Подтверждаются
реальные события `endCameraRendering`; ручной `Camera.Render` и альтернативный рендерер
не используются. Сборка сохраняет instancing-варианты процедурных материалов,
которые Unity не может обнаружить по ссылкам сцены до запуска.

## Лицензия: настройка владельца

Workflow использует ту же конфигурацию, что [Unity Editor CI](UNITY_CI.md):
GitHub Actions secrets `UNITY_LICENSE` (содержимое совместимого `.ulf`, не base64
всего файла), `UNITY_EMAIL`, `UNITY_PASSWORD`. Владелец должен предоставить действующую
лицензию, разрешённую для CI, и проверить её активацию для Unity 6000.6.9f1.
Наличие имён секретов ещё не подтверждает активацию. Не создавать и не коммитить
лицензионные файлы или Editor в проект; секреты вводятся через настройки GitHub.
Запуски сериализованы с Unity Editor CI, чтобы не активировать одну лицензию одновременно.
Если текущий тип лицензии не поддерживает этот способ активации, владельцу потребуется
совместимая CI-лицензия/лицензионный сервер и соответствующая настройка GameCI;
workflow не обходит лицензирование.

## Обычный runner и резервный runner с GPU

По умолчанию: `ubuntu-24.04`, Xvfb и Mesa/llvmpipe, принудительный OpenGL Core.
Это реальная программная растеризация URP, а не имитация скриншота. До загрузки
Unity выполняется `glxinfo -B`: требуется контекст OpenGL ≥4.5. Окончательное
подтверждение — **только успешный запуск Unity и пять проверенных кадров**.
Успешный GLX probe или наличие Docker-образа сами по себе не доказывают поддержку URP.

Если программный рендер не проходит, владелец может переключить тот же workflow
на выделенный Linux x64 runner с графическим ускорением. В Settings → Secrets and
variables → Actions → Variables установить:

```text
VISUAL_PREVIEW_RUNNER = ["self-hosted","linux","x64","evolution-visual-gpu"]
VISUAL_PREVIEW_BACKEND = hardware
```

Подготовка такого runner:

1. Установить актуальный драйвер NVIDIA/AMD/Intel и работающий Xorg-дисплей
   (например, `DISPLAY=:0`). Сервис Actions должен иметь доступ к этому дисплею;
   задать `DISPLAY` и при необходимости `XAUTHORITY` в окружении сервиса.
2. Установить `mesa-utils` (`glxinfo`), Python 3, `timeout`, Docker и системные
   библиотеки Unity Linux player (`libGL`, X11/Xcursor/Xrandr/Xinerama/Xi, ALSA).
   Runner должен иметь возможность запускать GameCI Docker-контейнер для сборки.
   Сам плеер рендерится **нативно на хосте**, GPU passthrough в Docker не нужен.
3. Зарегистрировать runner с меткой `evolution-visual-gpu`, выделить примерно
   50 ГиБ свободного диска и ≥16 ГиБ RAM. Автоматическая очистка SDK/диска выполняется
   только на disposable GitHub-hosted runner, не на этой машине.
4. От имени пользователя сервиса выполнить `glxinfo -B` и
   `EVOLUTION_VISUAL_BACKEND=hardware bash Tools/ci/visual_preview.sh --probe`.
   Проверка отклоняет llvmpipe/softpipe при выборе hardware. Затем запустить workflow.
   Открывать Xorg всем пользователям через `xhost +` не требуется.

Этот режим не переключается на программный рендер автоматически. Ошибка контекста,
шейдера, таймаут или пустой кадр делают workflow красным; заглушки не создаются.
Сведения об API, GPU/драйвере, Unity, камере, seed, тиках, глубинах, температуре,
скорости течения и реальных ресурсах записываются в manifest успешного запуска.

## Что проверяется автоматически

- Чистый checkout без `Library`, компиляция и сборка только нужной сцены точным Editor.
- Активный `UniversalRenderPipelineAsset`, не-Null графическое устройство,
  shader level ≥45, наличие и поддержка четырёх шейдеров микромира.
- Пять различных PNG нужного размера; непустой диапазон/дисперсия яркости,
  отсутствие характерных magenta пикселей ошибки шейдера.
- В ракурсе глубины есть ≥3 живых организма с разницей camera-space глубины ≥3;
  слои течения и температуры включены, рядом есть реальные пищевые ресурсы.
- Любая ошибка/exception/assert Unity прекращает захват. На всё выполнение плеера
  отведено шесть минут. Валидированный набор загружается только после полной проверки.
- Если отклонён настоящий кадр камеры, отдельный artifact `NOT-VALIDATED` сохраняет
  диагностический PNG и JSON с `passed=false`. Отчёт явно отличает его от успешного
  набора; пустые картинки программно не создаются. Глобальная дисперсия допускает
  разреженную сцену с небольшими яркими организмами, при этом постоянный цвет,
  отсутствие реальных кадров камеры и недостаточная глубина отклоняются.
- В artifacts попадают только перечисленные PNG и JSON: не Editor/player logs,
  не домашний каталог runner, не лицензии и не исполняемые файлы.

Это визуальное свидетельство для человека, **не автоматическое одобрение красоты**
и не pixel-perfect regression baseline. В Unity Editor ещё нужно оценить движение,
параллакс, управление камерой, прозрачность с разных сторон и удобство поиска пищи.
Проверка не заменяет старые EditMode/PlayMode smoke-тесты `CellPrototype`.

## Подтверждённый запуск

13 ноября 2026 года [Visual Preview #15](https://github.com/evgenijzingaev-dev/Evolution/actions/runs/43352991831)
успешно проверил коммит `df1d660f09b4106add8c1062521869804b3bbd0c` после чистого checkout.
[Пять настоящих PNG и manifest](https://github.com/evgenijzingaev-dev/Evolution/actions/runs/43352991831/artifacts/14005631005)
доступны в Artifacts до 27 ноября 2026 года.

- Unity **6000.6.9f1**, URP, Ubuntu 24.04, OpenGL Core 4.5,
  Mesa 25.2.8 / llvmpipe (LLVM 20.1.2): программный рендер подтверждён настоящими кадрами.
- Все пять PNG имеют 1920×1080; на каждый ракурс зарегистрированы четыре события
  рендера игровой камеры. В ракурсе глубины видны четыре живых организма
  с camera-space расстояниями 14,26–28,26.
- Кадры течений и температуры/пищи содержат существующий русский HUD:
  видны 23,8 °C, вектор/скорость потока и реальные количества ресурсов.
- Существующие секреты обеспечили активацию и возврат лицензии. Дополнительный GPU
  для проверенного варианта не требуется; конфигурация физического GPU пока не тестировалась.
- `Unable to load player prefs` появлялось при первом запуске чистого профиля и
  не препятствовало успешному рендеру. Пустой файл настроек для сокрытия сообщения не создавался.

Кадры показывают текущую графику прототипа. Они не означают художественную приёмку
или подтверждённую удобную читаемость слоёв; это по-прежнему нужно оценивать отдельно.

Локальный повтор после сборки плеера в пути workflow:

```bash
EVOLUTION_PREVIEW_SHA=local bash Tools/ci/visual_preview.sh
```

Без установленного Unity нельзя подтвердить компиляцию Unity API, URP и качество
снимков одними статическими проверками. Первый успешный Actions run и его manifest
нужно использовать как подтверждение выбранного runner; при отсутствии такого
запуска поддержка рендера остаётся непроверенной.

## Public JPEG previews

`Publish Visual Preview` runs after a successful trusted `Visual Preview/render`
job. Unity rendering, original PNG upload paths and artifact retention are
unchanged. The publisher downloads the exact validated artifact, checks its
native manifest against the render SHA and converts **12 actual frames** to
progressive JPEG (1440×810 or 1280×720). The validator reads the complete still
set, including the additional HUD frames. The water-only PNG is also required.
The division sequence, its metadata and video stay in the original artifact.

### Destination and owner setup

`Evolution` is private. Its raw image URLs failed anonymous verification on the
GitHub-hosted runner, despite working inside this connected ChatGPT environment.
A successful connected-environment request does not prove public availability.
The approved destination is a separate **public image-only repository**:
`evgenijzingaev-dev/Evolution-visual-previews`, branch `visual-previews`.
The game repository visibility is never changed.

The owner must complete these steps once:

1. Create `Evolution-visual-previews` under `evgenijzingaev-dev`, choose **Public**.
   An empty repository is fine. No game source or Unity files belong there.
2. Create a fine-grained GitHub token, select **only this image repository**, with
   **Contents: Read and write** (plus implicit Metadata: Read). No Actions,
   administration or access to the game repository is needed for this token.
3. In the private `Evolution` repository, add Actions secret
   **VISUAL_PREVIEW_PUBLISH_TOKEN** with this token. Do not paste it into chat,
   commit it or put it in a repository variable.
4. Rerun the latest failed `Publish Visual Preview` workflow/job for PR #20.
   The initial backfill targets PR #19 / successful native run `43409807998`.
   The original artifact must still be unexpired (14-day retention).

New publication PR #20 prepares these steps but cannot provision them itself:
the connected GitHub tools lack repository-creation/secret-write operations and
the cloud browser failed to start. No public delivery is claimed until the
runner verifies every image and the report job succeeds. Missing credentials
produce an explicit setup error before publication.

If destination rulesets cover `visual-previews`, allow this publishing credential
to create and force-update that branch. Game branches keep their usual rules.
The token is used only for the destination Git push. Unity license secrets are
never inherited or passed to the reusable publisher.

### Files, links and verification

Only these files are allowed on the image branch:

- `pr-<number>/*.jpg`: exactly 12 JPEGs, at most 350 KiB each;
- `pr-<number>/publication.json`: whitelisted provenance, dimensions and hashes;
- `pr-<number>/index.md`: twelve direct HTTPS image URLs and original PNG link;
- root `index.md`: navigation to retained PR folders.

Example URL:
`https://raw.githubusercontent.com/evgenijzingaev-dev/Evolution-visual-previews/visual-previews/pr-19/01-ocean.jpg`

The destination must pass an anonymous API check as the expected public
repository. Every raw image must then pass anonymous HTTP 200, image/jpeg,
SHA-256 and decoded dimension checks. CDN propagation is retried for up to five
minutes. Failure reports include safe per-file HTTP/error types, never response
bodies or credentials. Only successful verification permits a PR success comment
with all twelve links. The report job updates only its own marked bot comment.

### Trust boundary and permissions

Only this repository's `main` and `codex/*` source branches are trusted. Source
workflow path, head repository, destination PR association, successful render job
and validated upload are checked before accepting an artifact. Fork PRs and
Dependabot are excluded. There is no `pull_request_target` or secrets inheritance.
Collaborators able to push trusted workflow code are within this explicit trust
boundary; narrow the branch allowlist if collaboration permissions change.

The source job's ephemeral `GITHUB_TOKEN` has only `contents:read`, `actions:read`
and `pull-requests:read`. The scoped destination token is exposed only to the
credential-check and Git publication steps. The separate comment job has only
`pull-requests:write`, performs no checkout and executes no PR code. Artifacts,
logs, builds, licenses, PNG text/EXIF/ICC and arbitrary native metadata are not
copied into the public branch.

### Storage and concurrency

At most **8 PR folders / 32 MiB** are retained, one latest successful snapshot per
PR. Updating one PR preserves every other retained folder byte-for-byte, except
retention evictions. Older runs cannot roll back newer previews. The publisher
uses a parentless Git snapshot and `--force-with-lease` exclusively on the
image-only repository's `refs/heads/visual-previews`. Concurrent ref changes are
re-read and retried. This bounds reachable binary history; GitHub controls when
unreachable Git objects are garbage-collected, so disk reclamation is not
immediate. Evicted PR links eventually return 404. PNG artifacts retain their
original Actions retention. Branch links show the latest run; hashes and the
original artifact identify exact versions.

### Manual backfill and tests

The trusted bootstrap branch `codex/public-visual-previews` runs a lightweight PR
backfill from `Tools/ci/public_preview_request.json`; no new Unity build is needed.
Other branches publish only through a successful render's reusable workflow call.
Once installed on the default branch, **Publish Visual Preview → Run workflow**
accepts source run ID and destination PR number (0 auto-detects a unique PR).
Manual runs must select a trusted main/codex branch containing these scripts.

Local checks (Pillow 13.0.0):

```sh
python3 -B Tools/ci/test_public_previews.py
python3 -B Tools/ci/test_visual_preview.py
```

Publication unit tests use synthetic pixels only inside temporary test fixtures;
these are never published. Production requires successful native Unity evidence.
