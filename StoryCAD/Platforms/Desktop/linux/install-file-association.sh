#!/bin/sh
# Registers an unpackaged StoryCAD build with the current user's desktop: an application
# menu entry, the .stbx file type and its icon. A real package (AppImage, Flatpak, .deb)
# installs the same three files itself and does not need this script.
#
# Usage: install-file-association.sh /path/to/StoryCAD
#        install-file-association.sh --uninstall
set -eu

id=com.storybuilder.storycad
here=$(CDPATH= cd -- "$(dirname -- "$0")" && pwd)
data=${XDG_DATA_HOME:-$HOME/.local/share}

refresh() {
    update-mime-database "$data/mime" >/dev/null 2>&1 || true
    update-desktop-database "$data/applications" >/dev/null 2>&1 || true
    gtk-update-icon-cache -q -t "$data/icons/hicolor" >/dev/null 2>&1 || true
}

if [ "${1:-}" = "--uninstall" ]; then
    rm -f "$data/applications/$id.desktop" \
          "$data/mime/packages/$id.xml" \
          "$data/icons/hicolor/256x256/apps/$id.png"
    refresh
    echo "Removed the StoryCAD desktop entry and .stbx file type."
    exit 0
fi

if [ $# -ne 1 ] || [ ! -x "$1" ]; then
    echo "Usage: $0 /path/to/StoryCAD   (the StoryCAD executable)" >&2
    exit 1
fi
exe=$(CDPATH= cd -- "$(dirname -- "$1")" && pwd)/$(basename -- "$1")

mkdir -p "$data/applications" "$data/mime/packages" "$data/icons/hicolor/256x256/apps"
cp "$here/$id.png" "$data/icons/hicolor/256x256/apps/$id.png"
cp "$here/$id.xml" "$data/mime/packages/$id.xml"
# Quote the path so one with spaces still launches.
sed "s|^Exec=.*|Exec=\"$exe\" %f|" "$here/$id.desktop" > "$data/applications/$id.desktop"

refresh
xdg-mime default "$id.desktop" application/x-storycad 2>/dev/null || true
echo "Installed. .stbx files now open with $exe"
