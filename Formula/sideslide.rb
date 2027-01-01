class Sideslide < Formula
  desc "Touchpad edge sliders for brightness/volume + action picker"
  homepage "https://github.com/ShardulOnGit/SideSlide"
  license "MIT"

  # Version is updated automatically by release workflow
  version "1.3.2"
  sha256 "37ee4dbd24f19689243565cbed45274f1da325ccf70e76640e2c53cfce0d148f"

  # Windows binary - download URL pattern
  if OS.windows?
    url "https://github.com/ShardulOnGit/SideSlide/releases/download/v#{version}/SideSlide.exe"
  else
    # For macOS, we'd need a .app bundle or different distribution
    url "https://github.com/ShardulOnGit/SideSlide/releases/download/v#{version}/SideSlide.exe"
  end

  def install
    if OS.windows?
      bin.install "SideSlide.exe"
    else
      # macOS not yet packaged for Homebrew
      odie "macOS package not yet available. Build from source: https://github.com/ShardulOnGit/SideSlide/tree/main/SideSlideMac"
    end
  end

  def caveats
    if OS.windows?
      <<~EOS
        SideSlide installed to #{bin}/SideSlide.exe

        To run:
          SideSlide.exe --background

        Or create a shortcut in your Startup folder for auto-start.

        Settings: Right-click tray icon → Settings...
        Global hotkey: Ctrl+Alt+S

        Requires: Windows 10/11 with Precision Touchpad
      EOS
    end
  end

  test do
    # Test that binary runs and shows version
    system "#{bin}/SideSlide.exe", "--version" if OS.windows?
  end
end