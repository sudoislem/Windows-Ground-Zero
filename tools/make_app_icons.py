"""Download the original app logos for the Apps page into assets/icons/<key>.png.

Sources, in order of preference per app:
  * dashboard-icons (homarr-labs) and selfh.st/selfhst PNG icon sets
  * the vendor's own site touch icon / favicon
  * the vendor's own file in its GitHub repository (ICO or PNG)
  * Wikimedia Commons PNG rendering of the official logo
  * simple-icons SVG for DBeaver, LibreOffice and EA (needs Node and
    `npm install @resvg/resvg-js`; set NODE_PATH to that node_modules folder if
    it is not next to this script).

Run with:  python tools/make_app_icons.py
"""
import io
import os
import subprocess
import sys
import tempfile
import time
import urllib.parse
import urllib.request
from pathlib import Path

from PIL import Image

ROOT = Path(__file__).resolve().parent.parent
ICON_DIR = ROOT / "assets" / "icons"
ICON_DIR.mkdir(parents=True, exist_ok=True)
SIZE = 96

DASH = "https://cdn.jsdelivr.net/gh/homarr-labs/dashboard-icons/png/"
SELFH = "https://cdn.jsdelivr.net/gh/selfhst/icons/png/"
SIMPLE = "https://cdn.jsdelivr.net/npm/simple-icons@latest/icons/"

# app id -> (source kind, value[, extra])
APP_ICONS = {
    # ----- Browsers -----
    "Mozilla.Firefox": ("dash", "firefox"),
    "Google.Chrome": ("dash", "chrome"),
    "Brave.Brave": ("dash", "brave"),
    "Opera.Opera": ("dash", "opera"),
    "Vivaldi.Vivaldi": ("dash", "vivaldi"),
    "LibreWolf.LibreWolf": ("dash", "librewolf"),
    "Hibbiki.Chromium": ("dash", "chromium"),

    # ----- Communication -----
    "Mozilla.Thunderbird": ("dash", "thunderbird"),
    "Telegram.TelegramDesktop": ("dash", "telegram"),
    "Discord.Discord": ("dash", "discord"),
    "Zoom.Zoom": ("dash", "zoom"),
    "SlackTechnologies.Slack": ("dash", "slack"),
    "OpenWhisperSystems.Signal": ("selfh", "signal"),
    "Microsoft.Teams": ("dash", "microsoft-teams"),
    "TeamViewer.TeamViewer": ("fav", "teamviewer.com"),
    "AnyDesk.AnyDesk": ("dash", "anydesk"),

    # ----- AI tools -----
    "9NT1R1C2HH7J": ("dash", "chatgpt"),
    "9P9XG917PWCJ": ("dash", "perplexity"),
    "Anthropic.Claude": ("selfh", "claude"),
    "Ollama.Ollama": ("dash", "ollama"),
    "ElementLabs.LMStudio": ("fav", "lmstudio.ai"),

    # ----- Development -----
    "Microsoft.VisualStudioCode": ("dash", "vscode"),
    "Anysphere.Cursor": ("fav", "cursor.com"),
    "ZedIndustries.Zed": ("selfh", "zed"),
    "Anomaly.OpenCode.Desktop": ("dash", "opencode"),
    "Git.Git": ("dash", "git"),
    "OpenJS.NodeJS.LTS": ("dash", "nodejs"),
    "EclipseAdoptium.Temurin.25.JDK": ("fav", "adoptium.net"),
    "EclipseAdoptium.Temurin.27.JDK": ("fav", "adoptium.net"),
    "Python.Python.3.15": ("dash", "python"),
    "GoLang.Go": ("dash", "golang"),
    "Rustlang.Rustup": ("dash", "rust"),
    "RProject.R": ("url", "https://thumb.wikimedia.org/wikipedia/commons/thumb/1/1b/R_logo.svg/330px-R_logo.svg.png"),
    "BrechtSanders.WinLibs.POSIX.UCRT": ("fav", "mingw-w64.org"),
    "Microsoft.WindowsTerminal": ("selfh", "windows-terminal"),
    "Microsoft.PowerShell": ("dash", "powershell"),
    "Microsoft.VisualStudio.2022.Community": ("dash", "visual-studio-2022"),
    "JetBrains.IntelliJIDEA.Community": ("dash", "intellij"),
    "JetBrains.PyCharm.Community": ("url", "https://resources.jetbrains.com/storage/products/pycharm/img/meta/pycharm_logo_300x300.png"),
    "JetBrains.Toolbox": ("dash", "jetbrains-toolbox"),
    "Google.AndroidStudio": ("url", "https://thumb.wikimedia.org/wikipedia/commons/thumb/c/c1/Android_Studio_icon_%282023%29.svg/330px-Android_Studio_icon_%282023%29.svg.png"),
    "Postman.Postman": ("dash", "postman"),
    "DBeaver.DBeaver.Community": ("svg", "dbeaver", "382923"),
    "Docker.DockerDesktop": ("selfh", "docker"),
    "Microsoft.WSL": ("url", "https://raw.githubusercontent.com/microsoft/WSL/master/Images/Square44x44Logo.altform-unplated_targetsize-256.png"),
    "WinSCP.WinSCP": ("url", "https://raw.githubusercontent.com/winscp/winscp/master/source/resource/Application.ico"),
    "PuTTY.PuTTY": ("dash", "putty"),
    "WiresharkFoundation.Wireshark": ("dash", "wireshark"),
    "Notepad++.Notepad++": ("selfh", "notepad-plus-plus"),
    "SublimeHQ.SublimeText.4": ("fav", "sublimetext.com"),
    "Neovim.Neovim": ("dash", "neovim"),
    "GitHub.cli": ("dash", "github"),

    # ----- Media & creative -----
    "VideoLAN.VLC": ("fav", "videolan.org"),
    "Spotify.Spotify": ("dash", "spotify"),
    "OBSProject.OBSStudio": ("fav", "obsproject.com"),
    "Audacity.Audacity": ("dash", "audacity"),
    "dotPDN.PaintDotNet": ("url", "https://www.getpaint.net/apple-touch-icon.png"),
    "BlenderFoundation.Blender": ("dash", "blender"),
    "ShareX.ShareX": ("url", "https://raw.githubusercontent.com/ShareX/ShareX/master/ShareX.HelpersLib/Resources/ShareX_Icon.ico"),
    "GIMP.GIMP.3": ("dash", "gimp"),
    "Inkscape.Inkscape": ("selfh", "inkscape"),
    "KDE.Krita": ("fav", "krita.org"),
    "KDE.Kdenlive": ("fav", "kdenlive.org"),
    "HandBrake.HandBrake": ("dash", "handbrake"),
    "qBittorrent.qBittorrent": ("dash", "qbittorrent"),
    "Apple.iTunes": ("selfh", "itunes"),

    # ----- Gaming -----
    "Valve.Steam": ("dash", "steam"),
    "EpicGames.EpicGamesLauncher": ("dash", "epic-games"),
    "Ubisoft.Connect": ("url", "https://thumb.wikimedia.org/wikipedia/commons/thumb/7/78/Ubisoft_logo.svg/330px-Ubisoft_logo.svg.png"),
    "ElectronicArts.EADesktop": ("svg", "ea", "FF4747"),
    "GOG.Galaxy": ("url", "https://gogalaxy.gog-statics.com/build/images/galaxy-logo-fa7b4b2d.png"),
    "Unity.UnityHub": ("dash", "unity"),
    "GodotEngine.GodotEngine": ("dash", "godot"),

    # ----- Productivity -----
    "Notion.Notion": ("dash", "notion"),
    "Obsidian.Obsidian": ("dash", "obsidian"),
    "Microsoft.PowerToys": ("selfh", "microsoft-powertoys"),
    "Bitwarden.Bitwarden": ("dash", "bitwarden"),
    "KeePassXCTeam.KeePassXC": ("dash", "keepassxc"),
    "7zip.7zip": ("dash", "7zip"),
    "RARLab.WinRAR": ("url", "https://www.win-rar.com/fileadmin/images/apple-touch-icon.png"),
    "Google.GoogleDrive": ("dash", "google-drive"),
    "TheDocumentFoundation.LibreOffice": ("svg", "libreoffice", "18A303"),
    "Adobe.Acrobat.Reader.64-bit": ("selfh", "adobe-acrobat"),
    "SumatraPDF.SumatraPDF": ("url", "https://raw.githubusercontent.com/sumatrapdfreader/sumatrapdf/master/docs/favicon.ico"),

    # ----- Utilities -----
    "voidtools.Everything": ("fav", "voidtools.com"),
    "Rufus.Rufus": ("url", "https://raw.githubusercontent.com/pbatard/rufus/master/res/appstore/Images/Square44x44Logo.altform-unplated_targetsize-256.png"),
    "CPUID.CPU-Z": ("url", "https://thumb.wikimedia.org/wikipedia/commons/thumb/2/2a/CPU-Z_Icon.svg/330px-CPU-Z_Icon.svg.png"),
    "TechPowerUp.GPU-Z": ("url", "https://tpucdn.com/download/images/37_icon-v1795095291.png"),
    "REALiX.HWiNFO": ("url", "https://www.hwinfo.com/images/hwi_logo_flat_square_192.png"),
    "CrystalDewWorld.CrystalDiskInfo": ("url", "https://raw.githubusercontent.com/hiyohiyo/CrystalDiskInfo/master/resS/DiskInfo.ico"),
    "CrystalDewWorld.CrystalDiskMark": ("url", "https://raw.githubusercontent.com/hiyohiyo/CrystalDiskMark/master/res/DiskMark.ico"),
    "AntibodySoftware.WizTree": ("url", "https://diskanalyzer.com/apple-touch-icon.png"),
    "Proton.ProtonVPN": ("selfh", "proton-vpn"),
    "WireGuard.WireGuard": ("dash", "wireguard"),
    "Tailscale.Tailscale": ("dash", "tailscale"),
    "Oracle.VirtualBox": ("dash", "virtualbox"),
}


def icon_key(app_id):
    return "".join(c if c.isalnum() else "_" for c in app_id)


def fetch(url, timeout=30):
    req = urllib.request.Request(
        url,
        headers={
            "User-Agent": "Mozilla/5.0 (Windows NT 10.0; Win64; x64)",
            "Accept": "image/avif,image/webp,image/png,image/svg+xml,image/*,*/*;q=0.8",
        },
    )
    return urllib.request.urlopen(req, timeout=timeout).read()


def fetch_retry(url, tries=3):
    last = None
    for attempt in range(tries):
        try:
            return fetch(url)
        except Exception as ex:  # noqa: BLE001 - keep the last error for reporting
            last = ex
            time.sleep(1.5 * (attempt + 1))
    raise last


def load_raster(data):
    img = Image.open(io.BytesIO(data))
    img.load()
    if img.format == "ICO":
        sizes = img.info.get("sizes") or []
        if sizes:
            img = img.ico.getimage(max(sizes, key=lambda s: s[0] * s[1]))
    else:
        sizes = getattr(img, "ico", None)
        if sizes is not None:
            try:
                best = max(img.info.get("sizes") or [(img.size[0], img.size[1])], key=lambda s: s[0] * s[1])
                img = img.ico.getimage(best)
            except Exception:
                pass
    return img.convert("RGBA")


def render_svg(svg_bytes, width=256):
    """Rasterize an SVG with Node and @resvg/resvg-js."""
    work = Path(tempfile.mkdtemp(prefix="gz-icons-"))
    svg_path = work / "icon.svg"
    png_path = work / "icon.png"
    svg_path.write_bytes(svg_bytes)
    script = (
        "const fs=require('fs');const {Resvg}=require('@resvg/resvg-js');"
        "const svg=fs.readFileSync(process.argv[1],'utf8');"
        "const r=new Resvg(svg,{fitTo:{mode:'width',value:parseInt(process.argv[3],10)}});"
        "fs.writeFileSync(process.argv[2],r.render().asPng());"
    )
    try:
        subprocess.run(
            ["node", "-e", script, str(svg_path), str(png_path), str(width)],
            check=True,
            timeout=60,
        )
        return load_raster(png_path.read_bytes())
    except Exception as ex:
        raise RuntimeError(
            "SVG icons need Node and @resvg/resvg-js (npm install @resvg/resvg-js, "
            "then set NODE_PATH to its node_modules folder): " + str(ex)
        )
    finally:
        try:
            svg_path.unlink()
            png_path.unlink()
            work.rmdir()
        except OSError:
            pass


def download_icon(app_id, spec):
    kind = spec[0]
    if kind == "dash":
        return load_raster(fetch_retry(DASH + spec[1] + ".png"))
    if kind == "selfh":
        return load_raster(fetch_retry(SELFH + spec[1] + ".png"))
    if kind == "fav":
        url = "https://www.google.com/s2/favicons?domain=" + urllib.parse.quote(spec[1]) + "&sz=128"
        return load_raster(fetch_retry(url))
    if kind == "url":
        return load_raster(fetch_retry(spec[1]))
    if kind == "svg":
        svg = fetch_retry(SIMPLE + spec[1] + ".svg")
        text = svg.decode("utf-8")
        if "<svg " in text:
            text = text.replace("<svg ", '<svg fill="#' + spec[2] + '" ', 1)
        return render_svg(text.encode("utf-8"))
    raise ValueError("unknown icon source for " + app_id + ": " + str(spec))


def save_icon(img, out_path):
    img.thumbnail((SIZE - 8, SIZE - 8), Image.LANCZOS)
    canvas = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    canvas.paste(img, ((SIZE - img.width) // 2, (SIZE - img.height) // 2), img)
    canvas.save(out_path)


def main():
    failures = []
    for app_id, spec in APP_ICONS.items():
        out = ICON_DIR / (icon_key(app_id) + ".png")
        try:
            img = download_icon(app_id, spec)
            if img.width < 16 or img.height < 16:
                raise ValueError("icon too small: %dx%d" % (img.width, img.height))
            save_icon(img, out)
            print("ok  ", app_id, "(%s %s)" % (spec[0], spec[1]))
        except Exception as ex:  # noqa: BLE001 - report every failure at the end
            failures.append(app_id + ": " + str(ex))
            print("FAIL", app_id, str(ex))
    print("\nWrote %d icons to %s" % (len(APP_ICONS) - len(failures), ICON_DIR))
    if failures:
        print("%d failed:" % len(failures))
        for f in failures:
            print("  " + f)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
