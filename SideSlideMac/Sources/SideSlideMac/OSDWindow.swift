import Cocoa

// MARK: - OSD Window (On-Screen Display)

final class OSDWindow: NSWindow {
    private let label: String
    private let value: Double
    private let duration: Int
    private var progressView: CircularProgressView!
    private var dismissTimer: Timer?

    init(label: String, value: Double, duration: Int, atTop: Bool) {
        self.label = label
        self.value = value
        self.duration = duration

        let size = NSSize(width: 180, height: 180)
        var frame = NSRect(origin: .zero, size: size)

        if let screen = NSScreen.main {
            let screenFrame = atTop ? screen.frame : screen.visibleFrame
            frame.origin.x = (screenFrame.width - size.width) / 2
            frame.origin.y = atTop ? screenFrame.maxY - size.height - 40 : screenFrame.minY + 40
        }

        super.init(
            contentRect: frame,
            styleMask: [.borderless],
            backing: .buffered,
            defer: false
        )

        isOpaque = false
        backgroundColor = .clear
        hasShadow = true
        level = .floating
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle]
        animationBehavior = .utilityWindow

        setupUI()
    }

    private func setupUI() {
        let container = NSVisualEffectView()
        container.material = .hudWindow
        container.blendingMode = .behindWindow
        container.state = .active
        container.wantsLayer = true
        container.layer?.cornerRadius = 16
        container.layer?.masksToBounds = true

        contentView = container

        let stackView = NSStackView()
        stackView.orientation = .vertical
        stackView.alignment = .centerX
        stackView.spacing = 12
        stackView.translatesAutoresizingMaskIntoConstraints = false
        container.addSubview(stackView)

        // Circular progress
        progressView = CircularProgressView()
        progressView.progress = value
        progressView.translatesAutoresizingMaskIntoConstraints = false

        // Label
        let titleLabel = NSTextField(labelWithString: label)
        titleLabel.font = .systemFont(ofSize: 14, weight: .semibold)
        titleLabel.textColor = .labelColor

        let valueLabel = NSTextField(labelWithString: "\(Int(value * 100))%")
        valueLabel.font = .systemFont(ofSize: 28, weight: .bold, design: .rounded)
        valueLabel.textColor = .labelColor

        stackView.addArrangedSubview(progressView)
        stackView.addArrangedSubview(titleLabel)
        stackView.addArrangedSubview(valueLabel)

        NSLayoutConstraint.activate([
            stackView.centerXAnchor.constraint(equalTo: container.centerXAnchor),
            stackView.centerYAnchor.constraint(equalTo: container.centerYAnchor),
            progressView.widthAnchor.constraint(equalToConstant: 80),
            progressView.heightAnchor.constraint(equalToConstant: 80),
            container.widthAnchor.constraint(greaterThanOrEqualToConstant: 160),
            container.heightAnchor.constraint(greaterThanOrEqualToConstant: 160)
        ])

        // Initial animation
        container.alphaValue = 0
        animator().alphaValue = 1
    }

    func show() {
        makeKeyAndOrderFront(nil)

        dismissTimer = Timer.scheduledTimer(withTimeInterval: TimeInterval(duration) / 1000.0, repeats: false) { [weak self] _ in
            self?.dismiss()
        }
    }

    private func dismiss() {
        dismissTimer?.invalidate()
        dismissTimer = nil

        NSAnimationContext.runAnimationGroup { context in
            context.duration = 0.3
            context.timingFunction = CAMediaTimingFunction(name: .easeIn)
            self.animator().alphaValue = 0
        } completionHandler: {
            self.close()
        }
    }
}

// MARK: - Circular Progress View

final class CircularProgressView: NSView {
    var progress: Double = 0 {
        didSet { needsDisplay = true }
    }

    override func draw(_ dirtyRect: NSRect) {
        super.draw(dirtyRect)

        let center = CGPoint(x: bounds.midX, y: bounds.midY)
        let radius = min(bounds.width, bounds.height) / 2 - 4
        let lineWidth: CGFloat = 6

        // Background track
        let trackPath = NSBezierPath()
        trackPath.lineWidth = lineWidth
        trackPath.lineCapStyle = .round
        trackPath.appendArc(withCenter: center, radius: radius, startAngle: -90, endAngle: 270)
        NSColor.controlBackgroundColor.setStroke()
        trackPath.stroke()

        // Progress arc
        let progressPath = NSBezierPath()
        progressPath.lineWidth = lineWidth
        progressPath.lineCapStyle = .round
        let endAngle = -90 + 360 * progress
        progressPath.appendArc(withCenter: center, radius: radius, startAngle: -90, endAngle: endAngle)
        NSColor.controlAccentColor.setStroke()
        progressPath.stroke()
    }
}