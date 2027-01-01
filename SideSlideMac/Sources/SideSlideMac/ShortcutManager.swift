import Foundation

// MARK: - Shortcut Manager

/// Manages running Apple Shortcuts via the `shortcuts` command-line tool.
/// Requires macOS 12+ (Monterey) where the `shortcuts` CLI is available.
final class ShortcutManager {
    static let shared = ShortcutManager()

    private init() {}

    /// Check if the `shortcuts` command is available
    var isAvailable: Bool {
        let task = Process()
        task.launchPath = "/usr/bin/which"
        task.arguments = ["shortcuts"]
        task.standardOutput = Pipe()
        task.standardError = Pipe()
        task.launch()
        task.waitUntilExit()
        return task.terminationStatus == 0
    }

    /// List all available shortcuts
    func listShortcuts() -> [ShortcutInfo] {
        let task = Process()
        task.launchPath = "/usr/bin/shortcuts"
        task.arguments = ["list", "--output-format", "json"]
        let pipe = Pipe()
        task.standardOutput = pipe
        task.standardError = Pipe()
        task.launch()
        task.waitUntilExit()

        guard task.terminationStatus == 0,
              let data = try? pipe.fileHandleForReading.readToEnd(),
              let raw = try? JSONSerialization.jsonObject(with: data),
              let json = raw as? [[String: Any]] else {
            return []
        }

        return json.compactMap { dict in
            guard let name = dict["name"] as? String,
                  let identifier = dict["identifier"] as? String else { return nil }
            return ShortcutInfo(name: name, identifier: identifier)
        }
    }

    /// Run a shortcut by name or identifier
    func runShortcut(name: String, input: String? = nil, waitForCompletion: Bool = true) -> Result<String, Error> {
        let task = Process()
        task.launchPath = "/usr/bin/shortcuts"
        var args = ["run", name]
        if let input = input {
            args += ["-i", input]
        }
        task.arguments = args

        let outputPipe = Pipe()
        let errorPipe = Pipe()
        task.standardOutput = outputPipe
        task.standardError = errorPipe

        task.launch()
        if waitForCompletion {
            task.waitUntilExit()
        }

        let outputData = outputPipe.fileHandleForReading.readDataToEndOfFile()
        let errorData = errorPipe.fileHandleForReading.readDataToEndOfFile()
        let output = String(data: outputData, encoding: .utf8)?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""
        let error = String(data: errorData, encoding: .utf8)?.trimmingCharacters(in: .whitespacesAndNewlines) ?? ""

        if task.terminationStatus == 0 {
            return .success(output)
        } else {
            return .failure(ShortcutError.runFailed(name: name, error: error.isEmpty ? "Unknown error" : error))
        }
    }

    /// Run a shortcut asynchronously (fire and forget)
    func runShortcutAsync(name: String, input: String? = nil, completion: @escaping (Result<String, Error>) -> Void) {
        DispatchQueue.global(qos: .userInitiated).async {
            let result = self.runShortcut(name: name, input: input)
            DispatchQueue.main.async {
                completion(result)
            }
        }
    }
}

// MARK: - Supporting Types

struct ShortcutInfo: Codable, Hashable {
    let name: String
    let identifier: String
}

enum ShortcutError: LocalizedError {
    case runFailed(name: String, error: String)
    case notAvailable

    var errorDescription: String? {
        switch self {
        case .runFailed(let name, let error):
            return "Shortcut '\(name)' failed: \(error)"
        case .notAvailable:
            return "Shortcuts app not available (requires macOS 12+)"
        }
    }
}