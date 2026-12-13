# Jellyfin-Plugin Avatare

Avatar-Galerie für Profilbilder im Jellyfin-Web-Client. Auf der Seite **Profil** erscheint ein Button *Avatar auswählen*; jeder Nutzer ändert damit sein eigenes Bild (Admins über die Nutzerprofilseite auch fremde).

Basiert auf der Idee von [kalibrado/jf-avatars](https://github.com/kalibrado/jf-avatars) (MIT), die Bilder stammen aus [jf-avatars-images](https://github.com/kalibrado/jf-avatars-images).

## Unterschied zum ursprünglichen Skript

- Kein manuelles Eintragen in `index.html` oder JavaScript Injector nötig. Das Plugin trägt das Skript bei **jedem Serverstart** über das Plugin *File Transformation* ein und überlebt damit Jellyfin-Updates.
- Skript steckt im Plugin (kein CDN).
- Bildliste und Bilder werden vom Server geladen und lokal zwischengespeichert (`<DataPath>/jf-avatars`).
- Nutzt den `ApiClient` von Jellyfin Web statt fest verdrahteter Client-Daten.

## Voraussetzungen

- Jellyfin 12.x
- Plugin **File Transformation** (IAmParadox27) installiert

## Installation

1. Dashboard → Plugins → Repositories: `https://raw.githubusercontent.com/dominikramachers/jellyfin-plugin-avatars/main/manifest.json` hinzufügen.
2. Plugin *Avatare* installieren, Jellyfin neu starten.
3. Browser hart neu laden, Profil öffnen.

Das alte JS-Injector-Skript `JF-AVATARS` (falls vorhanden) entfernen, sonst wird es doppelt geladen.

## Einstellungen

Datei `plugins/configurations/Jellyfin.Plugin.Avatars.xml` (`CatalogUrl`, `CacheHours`). Bildliste neu laden (Admin): `POST /JfAvatars/Refresh`.

## Grenzen

Nur Web-Client (native Apps laden das Skript nicht).
