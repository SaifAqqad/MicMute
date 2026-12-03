# Homebrew cask for the own tap (SaifAqqad/homebrew-tap): brew install saifaqqad/tap/micmute
# MicMute isn't notarized, so the official homebrew/cask repository can't host it.
cask "micmute" do
  version "2.0.0"
  sha256 :no_check

  url "https://github.com/SaifAqqad/MicMute/releases/download/v#{version}/micmute-#{version}-osx-universal.zip"
  name "MicMute"
  desc "Microphone mute control with hotkeys, push-to-talk, OSD and an overlay"
  homepage "https://github.com/SaifAqqad/MicMute"

  depends_on macos: ">= :ventura"

  app "MicMute.app"
  binary "#{appdir}/MicMute.app/Contents/MacOS/MicMute", target: "micmute"

  caveats <<~EOS
    MicMute isn't notarized. The first time, open it from System Settings ▸ Privacy & Security ▸ "Open Anyway",
    or run: xattr -dr com.apple.quarantine /Applications/MicMute.app
    macOS asks again for Input Monitoring/Accessibility after each update.
  EOS
end
