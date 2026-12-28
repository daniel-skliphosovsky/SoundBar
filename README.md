# SoundBar

Минимальный шаблон native-приложения для macOS на .NET и AppKit. Приложение не
создаёт основное окно и работает как menu bar app: в строке меню отображается
`SoundBar`, а из меню можно выйти. Иконка в Dock и пункт в Cmd-Tab скрыты.

Для разработки нужен macOS и .NET 10 SDK с workload `macos`:

```sh
dotnet workload install macos
dotnet run --project SoundBar.csproj
```

`Info.plist` задаёт `LSUIElement`, а `AppDelegate` создаёт и удерживает
`NSStatusItem`. Используйте это приложение как основу для будущих функций
SoundBar.