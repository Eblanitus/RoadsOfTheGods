# Roads of the Gods

Мод для **RimWorld 1.7**, позволяющий строить и сносить дороги на карте мира караванами и исследовать древние дороги.

## Возможности
- Строительство и демонтаж дорог на карте мира силами караванов
- Древние стартовые дороги со сгенерированными хрониками
- Карточки дорог и руин прямо на глобусе
- Настройка стоимости и скорости строительства дорог в **Mod Settings**

## Метаданные
- **Версия игры:** RimWorld 1.7
- **PackageId:** `krote.roadsofthegods`
- **Автор:** krote

## Зависимости и порядок загрузки
- Требуется **Harmony** (`brrainz.harmony`).
- Загружать **после** `Harmony`.

## Установка
1. Скачайте репозиторий (или клонируйте его) в папку `RimWorld\Mods\RoadsOfTheGods`:
   ```powershell
   git clone https://github.com/Eblanitus/RoadsOfTheGods.git
   ```
2. Включите **Roads of the Gods** в списке модов в игре.

## Сборка из исходников
```powershell
dotnet build Source/RoadsOfTheGods.csproj -c Release
```
При нестандартном расположении игры укажите путь через параметр:
```powershell
dotnet build Source/RoadsOfTheGods.csproj -c Release -p:RimWorldDir="C:\Path\To\RimWorld"
```

## Лицензия
Распространяется под лицензией [MIT](LICENSE).
