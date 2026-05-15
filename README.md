# Bseprite 🎨

**Bseprite** is a lightweight, modern tilemap editor built with WinUI 3 and .NET 8. It provides an intuitive interface for creating tile-based maps for games or other creative projects.

![License](https://img.shields.io/badge/license-MIT-blue.svg)
![Platform](https://img.shields.io/badge/platform-Windows-0078d7.svg)

## ✨ Features

*   **Modern UI**: Beautiful Mica-based design that feels at home on Windows 11.
*   **Tileset Management**: Load multiple images as tilesets and switch between them seamlessly.
*   **Intuitive Editing**:
    *   **Draw Tool (B)**: Place tiles with grid-snapping or free-form placement (Hold `Ctrl`).
    *   **Eraser Tool (E)**: Quickly remove tiles.
    *   **Select Tool (V)**: Marquee select and drag tiles to rearrange your map.
*   **Flexible Grid**: Customize grid sizes (e.g., 16x16, 32x32) on the fly.
*   **Layer View**: Manage overlapping tiles at any position.
*   **Project Persistence**: Save and load your work as `.bsp` files.
*   **Export**: Export your complete map as a high-quality PNG image.
*   **Auto-Updates**: Automatically checks for new versions via GitHub Releases.

## 🚀 Getting Started

### Prerequisites

*   Windows 10 version 1809 (17763) or higher.
*   [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0).

### Installation

1.  Go to the [Releases](https://github.com/YOUR_GITHUB_USERNAME/Bseprite/releases) page.
2.  Download the latest `.msix` or `.exe` installer.
3.  Run the installer and follow the prompts.

## 🛠️ Development

If you want to build the project from source:

1.  Clone the repository:
    ```bash
    git clone https://github.com/YOUR_GITHUB_USERNAME/Bseprite.git
    ```
2.  Open `Bseprite.slnx` (or `.csproj`) in Visual Studio 2022.
3.  Ensure the "Windows App SDK" workload is installed.
4.  Build and Run (F5).

## 🔄 Auto-Update Mechanism

The app uses a custom `UpdateService` that:
1.  Fetches the latest release info from the GitHub API.
2.  Compares the local version with the remote tag (e.g., `v1.0.1`).
3.  Prompts the user to download if a new version is available.
