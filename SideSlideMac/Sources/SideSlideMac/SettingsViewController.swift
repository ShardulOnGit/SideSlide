import Cocoa

// MARK: - Settings View Controller

final class SettingsViewController: NSViewController {
    private let initialConfig: AppConfig
    private let onSave: (AppConfig) -> Void
    private var config: AppConfig

    // UI Components
    private var scrollView: NSScrollView!
    private var contentView: NSView!
    private var stackView: NSStackView!

    // Controls
    private var enabledSwitch: NSSwitch!
    private var swapSidesSwitch: NSSwitch!
    private var pinCursorSwitch: NSSwitch!
    private var invertDirectionSwitch: NSSwitch!
    private var adaptiveFineSwitch: NSSwitch!
    private var muteAtZeroSwitch: NSSwitch!
    private var topActionsEnabledSwitch: NSSwitch!
    private var autoStartSwitch: NSSwitch!
    private var osdAtTopSwitch: NSSwitch!
    private var hapticFeedbackSwitch: NSSwitch!

    private var sensitivitySlider: NSSlider!
    private var sensitivityLabel: NSTextField!
    private var edgeWidthSlider: NSSlider!
    private var edgeWidthLabel: NSTextField!
    private var activationSlider: NSSlider!
    private var activationLabel: NSTextField!
    private var gestureZoneSizeSlider: NSSlider!
    private var gestureZoneSizeLabel: NSTextField!
    private var durationSlider: NSSlider!
    private var durationLabel: NSTextField!

    private var globalBrightnessSlider: NSSlider!
    private var globalBrightnessLabel: NSTextField!

    private var displayStatusLabel: NSTextField!

    private var topActionPopups: [NSPopUpButton] = []
    private var touchpadPreview: TouchpadPreviewView!
    private var sliderFormatters: [ObjectIdentifier: (Double) -> String] = [:]
    private var sliderSteps: [ObjectIdentifier: Double] = [:]
    private var brightnessLabels: [String: NSTextField] = [:]
    private var brightnessSliders: [String: NSSlider] = [:]

    init(config: AppConfig, onSave: @escaping (AppConfig) -> Void) {
        self.initialConfig = config
        self.config = config
        self.onSave = onSave
        super.init(nibName: nil, bundle: nil)
    }

    required init?(coder: NSCoder) { fatalError("init(coder:) has not been implemented") }

    override func loadView() {
        view = NSView()
        view.wantsLayer = true
        view.layer?.backgroundColor = NSColor.windowBackgroundColor.cgColor

        setupScrollView()
        buildUI()
        populateControls()
        updatePreview()
    }

    private func setupScrollView() {
        scrollView = NSScrollView()
        scrollView.hasVerticalScroller = true
        scrollView.hasHorizontalScroller = false
        scrollView.autohidesScrollers = true
        scrollView.borderType = .noBorder
        scrollView.drawsBackground = false
        scrollView.translatesAutoresizingMaskIntoConstraints = false

        contentView = NSView()
        contentView.translatesAutoresizingMaskIntoConstraints = false

        stackView = NSStackView()
        stackView.orientation = .vertical
        stackView.alignment = .leading
        stackView.spacing = 16
        stackView.translatesAutoresizingMaskIntoConstraints = false
        stackView.edgeInsets = NSEdgeInsets(top: 20, left: 20, bottom: 20, right: 20)

        contentView.addSubview(stackView)
        scrollView.documentView = contentView
        view.addSubview(scrollView)

        NSLayoutConstraint.activate([
            scrollView.leadingAnchor.constraint(equalTo: view.leadingAnchor),
            scrollView.trailingAnchor.constraint(equalTo: view.trailingAnchor),
            scrollView.topAnchor.constraint(equalTo: view.topAnchor),
            scrollView.bottomAnchor.constraint(equalTo: view.bottomAnchor),

            contentView.leadingAnchor.constraint(equalTo: scrollView.contentView.leadingAnchor),
            contentView.trailingAnchor.constraint(equalTo: scrollView.contentView.trailingAnchor),
            contentView.topAnchor.constraint(equalTo: scrollView.contentView.topAnchor),
            contentView.bottomAnchor.constraint(equalTo: scrollView.contentView.bottomAnchor),
            contentView.widthAnchor.constraint(equalTo: scrollView.contentView.widthAnchor),

            stackView.leadingAnchor.constraint(equalTo: contentView.leadingAnchor),
            stackView.trailingAnchor.constraint(equalTo: contentView.trailingAnchor),
            stackView.topAnchor.constraint(equalTo: contentView.topAnchor),
            stackView.bottomAnchor.constraint(equalTo: contentView.bottomAnchor)
        ])
    }

    private func buildUI() {
        // Header
        stackView.addArrangedSubview(makeHeader())

        // Touchpad Preview
        touchpadPreview = TouchpadPreviewView()
        touchpadPreview.translatesAutoresizingMaskIntoConstraints = false
        touchpadPreview.widthAnchor.constraint(equalToConstant: 480).isActive = true
        touchpadPreview.heightAnchor.constraint(equalToConstant: 100).isActive = true
        let previewCard = makeCard(title: "Your Touchpad", content: touchpadPreview)
        stackView.addArrangedSubview(previewCard)

        // Controls Section
        stackView.addArrangedSubview(makeControlsSection())

        // Top-strip Actions Section
        stackView.addArrangedSubview(makeTopActionsSection())

        // Touch Response & OSD Section
        stackView.addArrangedSubview(makeResponseOSDSection())

        // Display Brightness Section (per-monitor)
        stackView.addArrangedSubview(makeDisplayBrightnessSection())

        // Footer Buttons
        stackView.addArrangedSubview(makeFooter())
    }

    // MARK: - Section Builders

    private func makeHeader() -> NSView {
        let container = NSView()
        container.translatesAutoresizingMaskIntoConstraints = false
        container.heightAnchor.constraint(equalToConstant: 56).isActive = true

        let iconView = NSImageView()
        iconView.image = NSImage(systemSymbolName: "touchpad.fill", accessibilityDescription: "SideSlide")
        iconView.contentTintColor = .controlAccentColor
        iconView.translatesAutoresizingMaskIntoConstraints = false
        container.addSubview(iconView)

        let title = NSTextField(labelWithString: "SideSlide")
        title.font = .systemFont(ofSize: 22, weight: .bold)
        title.textColor = .labelColor
        title.translatesAutoresizingMaskIntoConstraints = false
        container.addSubview(title)

        let subtitle = NSTextField(labelWithString: "Touchpad edge sliders and a quick-action picker. Changes apply on Save.")
        subtitle.font = .systemFont(ofSize: 12)
        subtitle.textColor = .secondaryLabelColor
        subtitle.translatesAutoresizingMaskIntoConstraints = false
        container.addSubview(subtitle)

        NSLayoutConstraint.activate([
            iconView.leadingAnchor.constraint(equalTo: container.leadingAnchor),
            iconView.centerYAnchor.constraint(equalTo: container.centerYAnchor),
            iconView.widthAnchor.constraint(equalToConstant: 36),
            iconView.heightAnchor.constraint(equalToConstant: 36),

            title.leadingAnchor.constraint(equalTo: iconView.trailingAnchor, constant: 10),
            title.topAnchor.constraint(equalTo: container.topAnchor, constant: 2),

            subtitle.leadingAnchor.constraint(equalTo: title.leadingAnchor),
            subtitle.topAnchor.constraint(equalTo: title.bottomAnchor, constant: 2),
            subtitle.trailingAnchor.constraint(equalTo: container.trailingAnchor)
        ])

        return container
    }

    private func makeCard(title: String, content: NSView) -> NSView {
        let card = NSVisualEffectView()
        card.material = .contentBackground
        card.blendingMode = .behindWindow
        card.state = .active
        card.wantsLayer = true
        card.layer?.cornerRadius = 12
        card.layer?.masksToBounds = true
        card.layer?.shadowColor = NSColor.black.cgColor
        card.layer?.shadowOpacity = 0.08
        card.layer?.shadowOffset = CGSize(width: 0, height: 2)
        card.layer?.shadowRadius = 4
        card.translatesAutoresizingMaskIntoConstraints = false

        let stack = NSStackView()
        stack.orientation = .vertical
        stack.alignment = .leading
        stack.spacing = 12
        stack.edgeInsets = NSEdgeInsets(top: 16, left: 16, bottom: 16, right: 16)
        stack.translatesAutoresizingMaskIntoConstraints = false
        card.addSubview(stack)

        let titleLabel = NSTextField(labelWithString: title)
        titleLabel.font = .systemFont(ofSize: 13, weight: .semibold)
        titleLabel.textColor = .labelColor
        stack.addArrangedSubview(titleLabel)

        stack.addArrangedSubview(content)

        NSLayoutConstraint.activate([
            stack.leadingAnchor.constraint(equalTo: card.leadingAnchor),
            stack.trailingAnchor.constraint(equalTo: card.trailingAnchor),
            stack.topAnchor.constraint(equalTo: card.topAnchor),
            stack.bottomAnchor.constraint(equalTo: card.bottomAnchor),
            card.widthAnchor.constraint(equalToConstant: 480)
        ])

        return card
    }

    private func makeControlsSection() -> NSView {
        let content = NSStackView()
        content.orientation = .vertical
        content.spacing = 10
        content.alignment = .leading

        let controlAction = #selector(controlChanged(_:))

        // Enable edge sliders
        enabledSwitch = makeSwitch(action: controlAction)
        content.addArrangedSubview(makeSwitchRow(title: "Enable edge sliders", toggle: enabledSwitch))

        // Swap sides
        swapSidesSwitch = makeSwitch(action: controlAction)
        content.addArrangedSubview(makeSwitchRow(title: "Swap sides (left = volume, right = brightness)", toggle: swapSidesSwitch))

        // Invert direction
        invertDirectionSwitch = makeSwitch(action: controlAction)
        content.addArrangedSubview(makeSwitchRow(title: "Invert slide direction", toggle: invertDirectionSwitch))

        // Pin cursor
        pinCursorSwitch = makeSwitch(action: controlAction)
        content.addArrangedSubview(makeSwitchRow(title: "Pin cursor while sliding", toggle: pinCursorSwitch))

        // Adaptive fine
        adaptiveFineSwitch = makeSwitch(action: controlAction)
        content.addArrangedSubview(makeSwitchRow(title: "Adaptive fine control (slow slides give finer steps)", toggle: adaptiveFineSwitch))

        // Mute at zero
        muteAtZeroSwitch = makeSwitch(action: controlAction)
        content.addArrangedSubview(makeSwitchRow(title: "Mute audio when volume reaches 0%", toggle: muteAtZeroSwitch))

        // Auto-start
        autoStartSwitch = makeSwitch(action: controlAction)
        content.addArrangedSubview(makeSwitchRow(title: "Start with macOS (login)", toggle: autoStartSwitch))

        // Haptic feedback
        hapticFeedbackSwitch = makeSwitch(action: controlAction)
        content.addArrangedSubview(makeSwitchRow(title: "Haptic feedback on trackpad gestures", toggle: hapticFeedbackSwitch))

        return makeCard(title: "Controls", content: content)
    }

    private func makeTopActionsSection() -> NSView {
        let content = NSStackView()
        content.orientation = .vertical
        content.spacing = 12
        content.alignment = .leading

        topActionsEnabledSwitch = makeSwitch(action: #selector(topActionsToggled(_:)))
        content.addArrangedSubview(makeSwitchRow(title: "Enable top-strip action picker (swipe left/right along the top)", toggle: topActionsEnabledSwitch))

        // 5 slots in a grid
        let grid = NSStackView()
        grid.orientation = .horizontal
        grid.spacing = 16
        grid.distribution = .fillEqually
        grid.alignment = .top

        for i in 0..<5 {
            let column = NSStackView()
            column.orientation = .vertical
            column.spacing = 6
            column.alignment = .leading

            let slotLabel = NSTextField(labelWithString: "Slot \(i + 1)")
            slotLabel.font = .systemFont(ofSize: 11, weight: .medium)
            slotLabel.textColor = .secondaryLabelColor
            column.addArrangedSubview(slotLabel)

            let popup = NSPopUpButton()
            popup.translatesAutoresizingMaskIntoConstraints = false
            popup.widthAnchor.constraint(equalToConstant: 200).isActive = true
            for action in QuickAction.all {
                popup.addItem(withTitle: action.label)
                popup.lastItem?.image = NSImage(systemSymbolName: action.symbol, accessibilityDescription: action.label)
                popup.lastItem?.representedObject = action.key
            }
            // Add "Run Shortcut..." option
            popup.addItem(withTitle: "Run Shortcut...")
            popup.lastItem?.image = NSImage(systemSymbolName: "shortcuts", accessibilityDescription: "Run Shortcut")
            popup.lastItem?.representedObject = "shortcut:__picker__"
            popup.target = self
            popup.action = #selector(topActionChanged(_:))
            popup.tag = i
            topActionPopups.append(popup)
            column.addArrangedSubview(popup)

            grid.addArrangedSubview(column)
        }

        content.addArrangedSubview(grid)

        return makeCard(title: "Top-strip Actions", content: content)
    }

    private func makeResponseOSDSection() -> NSView {
        let content = NSStackView()
        content.orientation = .vertical
        content.spacing = 16
        content.alignment = .leading

        // Sensitivity
        let sensRow = makeSliderRow(
            title: "Sensitivity",
            min: 0.2, max: 3.0, step: 0.05,
            value: config.sensitivity,
            format: { "\(String(format: "%.2f", $0))x" },
            slider: &sensitivitySlider,
            label: &sensitivityLabel,
            action: #selector(sliderChanged(_:))
        )
        content.addArrangedSubview(sensRow)

        // Edge width
        let edgeRow = makeSliderRow(
            title: "Edge width",
            min: 0.05, max: 0.25, step: 0.01,
            value: config.edgeWidth,
            format: { "\(Int($0 * 100))%" },
            slider: &edgeWidthSlider,
            label: &edgeWidthLabel,
            action: #selector(sliderChanged(_:))
        )
        content.addArrangedSubview(edgeRow)

        // Start distance (activation)
        let actRow = makeSliderRow(
            title: "Start distance",
            min: 0.01, max: 0.08, step: 0.005,
            value: config.activationDistance,
            format: { "\(Int($0 * 100))%" },
            slider: &activationSlider,
            label: &activationLabel,
            action: #selector(sliderChanged(_:))
        )
        content.addArrangedSubview(actRow)

        // Gesture zone size
        let zoneSizeRow = makeSliderRow(
            title: "Gesture zone size",
            min: 0.5, max: 2.0, step: 0.05,
            value: config.gestureZoneSize,
            format: { "\(Int($0 * 100))%" },
            slider: &gestureZoneSizeSlider,
            label: &gestureZoneSizeLabel,
            action: #selector(sliderChanged(_:))
        )
        content.addArrangedSubview(zoneSizeRow)

        // OSD Position
        let posRow = NSStackView()
        posRow.orientation = .horizontal
        posRow.spacing = 12
        posRow.alignment = .centerY

        let posLabel = NSTextField(labelWithString: "OSD Position")
        posLabel.font = .systemFont(ofSize: 13)
        posLabel.widthAnchor.constraint(equalToConstant: 110).isActive = true

        osdAtTopSwitch = NSSwitch()
        osdAtTopSwitch.target = self
        osdAtTopSwitch.action = #selector(controlChanged(_:))

        let posDesc = NSTextField(labelWithString: osdAtTopSwitch.state == .on ? "Top of screen" : "Bottom of screen")
        posDesc.font = .systemFont(ofSize: 12)
        posDesc.textColor = .secondaryLabelColor
        posDesc.tag = 999 // for updating

        posRow.addArrangedSubview(posLabel)
        posRow.addArrangedSubview(osdAtTopSwitch)
        posRow.addArrangedSubview(posDesc)

        content.addArrangedSubview(posRow)

        // Visible for (duration)
        let durRow = makeSliderRow(
            title: "Visible for",
            min: 400, max: 5000, step: 100,
            value: Double(config.osdDurationMs),
            format: { "\(String(format: "%.1f", $0 / 1000))s" },
            slider: &durationSlider,
            label: &durationLabel,
            action: #selector(sliderChanged(_:))
        )
        content.addArrangedSubview(durRow)

        // Display status & refresh
        let displayRow = NSStackView()
        displayRow.orientation = .horizontal
        displayRow.spacing = 12
        displayRow.alignment = .centerY

        let displayLabel = NSTextField(labelWithString: "External Displays")
        displayLabel.font = .systemFont(ofSize: 13)
        displayLabel.widthAnchor.constraint(equalToConstant: 110).isActive = true

        let refreshBtn = NSButton(title: "Refresh Displays", target: self, action: #selector(refreshDisplays))
        refreshBtn.bezelStyle = .rounded
        refreshBtn.controlSize = .regular
        refreshBtn.translatesAutoresizingMaskIntoConstraints = false

        displayStatusLabel = NSTextField(labelWithString: "Scanning…")
        displayStatusLabel.font = .systemFont(ofSize: 12)
        displayStatusLabel.textColor = .secondaryLabelColor

        displayRow.addArrangedSubview(displayLabel)
        displayRow.addArrangedSubview(refreshBtn)
        displayRow.addArrangedSubview(displayStatusLabel)

        content.addArrangedSubview(displayRow)

        updateDisplayStatus()

        return makeCard(title: "Touch Response & On-Screen Display", content: content)
    }

    private func makeDisplayBrightnessSection() -> NSView {
        let content = NSStackView()
        content.orientation = .vertical
        content.spacing = 12
        content.alignment = .leading

        let displayInfos = BrightnessManager.shared.getDisplayInfos()
        
        if displayInfos.isEmpty {
            let label = NSTextField(labelWithString: "No displays detected")
            label.font = .systemFont(ofSize: 13)
            label.textColor = .secondaryLabelColor
            content.addArrangedSubview(label)
        } else {
            // Global brightness slider (applies to all displays)
            let globalRow = makeSliderRow(
                title: "Brightness (all displays)",
                min: 0.0, max: 1.0, step: 0.01,
                value: BrightnessManager.shared.getBrightness(),
                format: { "\(Int($0 * 100))%" },
                slider: &globalBrightnessSlider,
                label: &globalBrightnessLabel,
                action: #selector(globalBrightnessChanged(_:))
            )
            content.addArrangedSubview(globalRow)

            // Per-monitor brightness controls
            let separator = NSBox()
            separator.boxType = .separator
            separator.translatesAutoresizingMaskIntoConstraints = false
            separator.heightAnchor.constraint(equalToConstant: 1).isActive = true
            content.addArrangedSubview(separator)

            let perMonitorLabel = NSTextField(labelWithString: "Per-Monitor Brightness")
            perMonitorLabel.font = .systemFont(ofSize: 13, weight: .semibold)
            perMonitorLabel.textColor = .secondaryLabelColor
            content.addArrangedSubview(perMonitorLabel)

            for info in displayInfos {
                if !info.supportsDDC && !info.isBuiltIn { continue }
                
                let monitorRow = NSStackView()
                monitorRow.orientation = .horizontal
                monitorRow.spacing = 12
                monitorRow.alignment = .centerY

                let nameLabel = NSTextField(labelWithString: info.name)
                nameLabel.font = .systemFont(ofSize: 13)
                nameLabel.widthAnchor.constraint(equalToConstant: 110).isActive = true

                let typeLabel = NSTextField(labelWithString: info.displayType)
                typeLabel.font = .systemFont(ofSize: 11)
                typeLabel.textColor = .tertiaryLabelColor
                typeLabel.widthAnchor.constraint(equalToConstant: 120).isActive = true

                let slider = NSSlider(value: BrightnessManager.shared.getBrightness(for: info.id),
                                    minValue: 0.0, maxValue: 1.0, target: self, action: #selector(monitorBrightnessChanged(_:)))
                slider.translatesAutoresizingMaskIntoConstraints = false
                slider.widthAnchor.constraint(equalToConstant: 200).isActive = true
                slider.identifier = NSUserInterfaceItemIdentifier(info.id)

                let label = NSTextField(labelWithString: "\(Int(BrightnessManager.shared.getBrightness(for: info.id) * 100))%")
                label.font = NSFont.monospacedDigitSystemFont(ofSize: 13, weight: .medium)
                label.textColor = .controlAccentColor
                label.widthAnchor.constraint(equalToConstant: 50).isActive = true
                label.identifier = NSUserInterfaceItemIdentifier("label-\(info.id)")
                brightnessSliders[info.id] = slider
                brightnessLabels[info.id] = label

                monitorRow.addArrangedSubview(nameLabel)
                monitorRow.addArrangedSubview(typeLabel)
                monitorRow.addArrangedSubview(slider)
                monitorRow.addArrangedSubview(label)

                content.addArrangedSubview(monitorRow)
            }
        }

        return makeCard(title: "Display Brightness", content: content)
    }

    private func makeFooter() -> NSView {
        let container = NSView()
        container.translatesAutoresizingMaskIntoConstraints = false
        container.heightAnchor.constraint(equalToConstant: 44).isActive = true

        let resetBtn = NSButton(title: "Reset defaults", target: self, action: #selector(resetDefaults))
        resetBtn.bezelStyle = .rounded
        resetBtn.controlSize = .regular
        resetBtn.translatesAutoresizingMaskIntoConstraints = false
        container.addSubview(resetBtn)

        let cancelBtn = NSButton(title: "Cancel", target: self, action: #selector(cancel))
        cancelBtn.bezelStyle = .rounded
        cancelBtn.controlSize = .regular
        cancelBtn.translatesAutoresizingMaskIntoConstraints = false
        container.addSubview(cancelBtn)

        let saveBtn = NSButton(title: "Save", target: self, action: #selector(save))
        saveBtn.bezelStyle = .rounded
        saveBtn.controlSize = .regular
        saveBtn.keyEquivalent = "\r"
        saveBtn.translatesAutoresizingMaskIntoConstraints = false
        container.addSubview(saveBtn)

        NSLayoutConstraint.activate([
            resetBtn.leadingAnchor.constraint(equalTo: container.leadingAnchor),
            resetBtn.centerYAnchor.constraint(equalTo: container.centerYAnchor),

            saveBtn.trailingAnchor.constraint(equalTo: container.trailingAnchor),
            saveBtn.centerYAnchor.constraint(equalTo: container.centerYAnchor),

            cancelBtn.trailingAnchor.constraint(equalTo: saveBtn.leadingAnchor, constant: -12),
            cancelBtn.centerYAnchor.constraint(equalTo: container.centerYAnchor)
        ])

        return container
    }

    // MARK: - Control Factories

    private func makeSwitch(action: Selector) -> NSSwitch {
        let sw = NSSwitch()
        sw.target = self
        sw.action = action
        return sw
    }

    private func makeSwitchRow(title: String, toggle: NSSwitch) -> NSView {
        let row = NSStackView()
        row.orientation = .horizontal
        row.spacing = 12
        row.alignment = .centerY
        row.translatesAutoresizingMaskIntoConstraints = false
        row.widthAnchor.constraint(equalToConstant: 448).isActive = true

        let label = NSTextField(labelWithString: title)
        label.font = .systemFont(ofSize: 13)

        // Spacer pushes the switch to the trailing edge.
        let spacer = NSView()
        spacer.setContentHuggingPriority(.defaultLow, for: .horizontal)

        row.addArrangedSubview(label)
        row.addArrangedSubview(spacer)
        row.addArrangedSubview(toggle)
        return row
    }

    private func makeSliderRow(
        title: String,
        min: Double, max: Double, step: Double,
        value: Double,
        format: @escaping (Double) -> String,
        slider: inout NSSlider!,
        label: inout NSTextField!,
        action: Selector
    ) -> NSView {
        let row = NSStackView()
        row.orientation = .horizontal
        row.spacing = 12
        row.alignment = .centerY

        let titleLabel = NSTextField(labelWithString: title)
        titleLabel.font = .systemFont(ofSize: 13)
        titleLabel.widthAnchor.constraint(equalToConstant: 110).isActive = true

        let newSlider = NSSlider(value: value, minValue: min, maxValue: max, target: self, action: action)
        newSlider.numberOfTickMarks = 0
        newSlider.allowsTickMarkValuesOnly = false
        newSlider.translatesAutoresizingMaskIntoConstraints = false
        newSlider.widthAnchor.constraint(equalToConstant: 240).isActive = true
        slider = newSlider

        let valueLabel = NSTextField(labelWithString: format(value))
        valueLabel.font = NSFont.monospacedDigitSystemFont(ofSize: 13, weight: .medium)
        valueLabel.textColor = .controlAccentColor
        valueLabel.widthAnchor.constraint(equalToConstant: 60).isActive = true
        label = valueLabel

        row.addArrangedSubview(titleLabel)
        row.addArrangedSubview(newSlider)
        row.addArrangedSubview(valueLabel)

        // Keep the value formatter and step so sliderChanged can snap and refresh the label.
        sliderFormatters[ObjectIdentifier(newSlider)] = format
        sliderSteps[ObjectIdentifier(newSlider)] = step

        return row
    }

    // MARK: - Population & Sync

    private func populateControls() {
        enabledSwitch.state = config.enabled ? .on : .off
        swapSidesSwitch.state = config.swapSides ? .on : .off
        pinCursorSwitch.state = config.pinCursor ? .on : .off
        invertDirectionSwitch.state = config.invertDirection ? .on : .off
        adaptiveFineSwitch.state = config.adaptiveFine ? .on : .off
        muteAtZeroSwitch.state = config.muteAtZero ? .on : .off
        topActionsEnabledSwitch.state = config.topActionsEnabled ? .on : .off
        autoStartSwitch.state = isAutoStartEnabled() ? .on : .off
        osdAtTopSwitch.state = config.osdAtTop ? .on : .off
        hapticFeedbackSwitch.state = config.hapticFeedbackEnabled ? .on : .off
        if let desc = view.viewWithTag(999) as? NSTextField {
            desc.stringValue = config.osdAtTop ? "Top of screen" : "Bottom of screen"
        }

        sensitivitySlider.doubleValue = config.sensitivity
        sensitivityLabel.stringValue = String(format: "%.2fx", config.sensitivity)
        edgeWidthSlider.doubleValue = config.edgeWidth
        edgeWidthLabel.stringValue = "\(Int(config.edgeWidth * 100))%"
        activationSlider.doubleValue = config.activationDistance
        activationLabel.stringValue = "\(Int(config.activationDistance * 100))%"
        gestureZoneSizeSlider.doubleValue = config.gestureZoneSize
        gestureZoneSizeLabel.stringValue = "\(Int(config.gestureZoneSize * 100))%"
        durationSlider.doubleValue = Double(config.osdDurationMs)
        durationLabel.stringValue = String(format: "%.1fs", Double(config.osdDurationMs) / 1000)

        for (i, popup) in topActionPopups.enumerated() {
            let key = i < config.topActions.count ? config.topActions[i] : QuickAction.none.key
            if let idx = popup.itemArray.firstIndex(where: { ($0.representedObject as? String) == key }) {
                popup.selectItem(at: idx)
            }
        }

        updateTopActionsEnabled()

        // Apply saved per-monitor brightness overrides
        BrightnessManager.shared.applyOverrides(config.displayBrightnessOverrides)
    }

    private func updatePreview() {
        touchpadPreview.config = config
        touchpadPreview.needsDisplay = true
    }

    private func updateTopActionsEnabled() {
        let enabled = topActionsEnabledSwitch.state == .on
        for popup in topActionPopups {
            popup.isEnabled = enabled
        }
    }

    // MARK: - Actions

    @objc private func controlChanged(_ sender: NSControl) {
        guard let sw = sender as? NSSwitch else { return }
        let isOn = sw.state == .on
        if sw === enabledSwitch {
            config.enabled = isOn
        } else if sw === swapSidesSwitch {
            config.swapSides = isOn
        } else if sw === pinCursorSwitch {
            config.pinCursor = isOn
        } else if sw === invertDirectionSwitch {
            config.invertDirection = isOn
        } else if sw === adaptiveFineSwitch {
            config.adaptiveFine = isOn
        } else if sw === muteAtZeroSwitch {
            config.muteAtZero = isOn
        } else if sw === topActionsEnabledSwitch {
            config.topActionsEnabled = isOn
            updateTopActionsEnabled()
        } else if sw === autoStartSwitch {
            setAutoStartEnabled(isOn)
        } else if sw === osdAtTopSwitch {
            config.osdAtTop = isOn
            if let desc = view.viewWithTag(999) as? NSTextField {
                desc.stringValue = isOn ? "Top of screen" : "Bottom of screen"
            }
        } else if sw === hapticFeedbackSwitch {
            config.hapticFeedbackEnabled = isOn
            HapticFeedbackManager.shared.setEnabled(config.hapticFeedbackEnabled)
        }
        updatePreview()
    }

    @objc private func topActionsToggled(_ sender: NSSwitch) {
        config.topActionsEnabled = sender.state == .on
        updateTopActionsEnabled()
        updatePreview()
    }

    @objc private func topActionChanged(_ sender: NSPopUpButton) {
        let slot = sender.tag
        if let key = sender.selectedItem?.representedObject as? String {
            if key == "shortcut:__picker__" {
                // Show shortcut picker dialog
                showShortcutPicker(for: sender, slot: slot)
            } else {
                if slot < config.topActions.count {
                    config.topActions[slot] = key
                } else {
                    config.topActions.append(key)
                }
            }
        }
    }

    private func showShortcutPicker(for popup: NSPopUpButton, slot: Int) {
        let shortcuts = ShortcutManager.shared.listShortcuts()

        let alert = NSAlert()
        alert.messageText = "Select a Shortcut"
        alert.informativeText = "Choose a shortcut to run from the top-strip picker (Slot \(slot + 1))."

        let popupButton = NSPopUpButton(frame: NSRect(x: 0, y: 0, width: 300, height: 28))
        popupButton.addItem(withTitle: "Cancel")
        popupButton.lastItem?.representedObject = "cancel"
        for shortcut in shortcuts {
            popupButton.addItem(withTitle: shortcut.name)
            popupButton.lastItem?.representedObject = shortcut.name
        }
        alert.accessoryView = popupButton

        alert.addButton(withTitle: "OK")
        alert.addButton(withTitle: "Cancel")

        let response = alert.runModal()
        guard response == .alertFirstButtonReturn,
              let selectedKey = popupButton.selectedItem?.representedObject as? String,
              selectedKey != "cancel" else {
            // User cancelled - revert to first item
            if popup.itemArray.count > 1 {
                popup.selectItem(at: 0)
            }
            return
        }

        let shortcutKey = QuickAction.makeShortcutAction(name: selectedKey).key
        if slot < config.topActions.count {
            config.topActions[slot] = shortcutKey
        } else {
            config.topActions.append(shortcutKey)
        }
        // Update the main popup to show the selected shortcut
        popup.selectItem(withTitle: "Shortcut: \(selectedKey)")
    }

    @objc private func sliderChanged(_ sender: NSSlider) {
        let id = ObjectIdentifier(sender)
        if let step = sliderSteps[id], step > 0 {
            let snapped = (sender.doubleValue / step).rounded() * step
            let clamped = Swift.min(sender.maxValue, Swift.max(sender.minValue, snapped))
            if abs(clamped - sender.doubleValue) > 1e-9 {
                sender.doubleValue = clamped
            }
        }
        let formatted = sliderFormatters[id]?(sender.doubleValue) ?? ""

        if sender === sensitivitySlider {
            config.sensitivity = sender.doubleValue
            sensitivityLabel.stringValue = formatted
        } else if sender === edgeWidthSlider {
            config.edgeWidth = sender.doubleValue
            edgeWidthLabel.stringValue = formatted
        } else if sender === activationSlider {
            config.activationDistance = sender.doubleValue
            activationLabel.stringValue = formatted
        } else if sender === durationSlider {
            config.osdDurationMs = Int(sender.doubleValue)
            durationLabel.stringValue = formatted
        } else if sender === gestureZoneSizeSlider {
            config.gestureZoneSize = sender.doubleValue
            gestureZoneSizeLabel.stringValue = formatted
        }
        updatePreview()
    }

    @objc private func globalBrightnessChanged(_ sender: NSSlider) {
        let value = sender.doubleValue
        globalBrightnessLabel.stringValue = "\(Int(value * 100))%"
        BrightnessManager.shared.setBrightness(value)

        // Update per-monitor sliders and labels to match.
        for (id, label) in brightnessLabels {
            label.stringValue = "\(Int(value * 100))%"
            brightnessSliders[id]?.doubleValue = value
        }
        updatePreview()
    }

    @objc private func monitorBrightnessChanged(_ sender: NSSlider) {
        guard let id = sender.identifier?.rawValue else { return }
        let value = sender.doubleValue
        brightnessLabels[id]?.stringValue = "\(Int(value * 100))%"
        BrightnessManager.shared.setBrightness(value, for: id)
        updatePreview()
    }

    @objc private func resetDefaults() {
        // No confirmation dialog - immediate reset (Cancel button exists for accidental clicks)
        config = AppConfig()
        populateControls()
        updatePreview()
    }

    @objc private func cancel() {
        view.window?.close()
    }

    @objc private func save() {
        // Save current brightness overrides
        config.displayBrightnessOverrides = BrightnessManager.shared.getOverrides()
        onSave(config)
        view.window?.close()
    }

    @objc private func refreshDisplays() {
        BrightnessManager.shared.refreshDisplays()
        updateDisplayStatus()
        touchpadPreview.needsDisplay = true
    }

    private func updateDisplayStatus() {
        let builtIn = BrightnessManager.shared.builtInDisplays.count
        let external = BrightnessManager.shared.externalDisplays.count
        if builtIn > 0 && external > 0 {
            displayStatusLabel.stringValue = "\(builtIn) built-in, \(external) external (DDC)"
        } else if builtIn > 0 {
            displayStatusLabel.stringValue = "\(builtIn) built-in display(s)"
        } else if external > 0 {
            displayStatusLabel.stringValue = "\(external) external display(s) via DDC"
        } else {
            displayStatusLabel.stringValue = "No displays detected"
        }
    }

    // MARK: - Auto-start helpers

    private func isAutoStartEnabled() -> Bool {
        let task = Process()
        task.launchPath = "/usr/bin/osascript"
        task.arguments = [
            "-e", "tell application \"System Events\" to get the name of every login item"
        ]
        let pipe = Pipe()
        task.standardOutput = pipe
        task.launch()
        task.waitUntilExit()
        let data = pipe.fileHandleForReading.readDataToEndOfFile()
        let output = String(data: data, encoding: .utf8) ?? ""
        return output.contains("SideSlide")
    }

    private func setAutoStartEnabled(_ enabled: Bool) {
        let appPath = Bundle.main.bundlePath
        let script = enabled
            ? "osascript -e 'tell application \"System Events\" to make login item at end with properties {path:\"\(appPath)\", hidden:false}'"
            : "osascript -e 'tell application \"System Events\" to delete login item \"SideSlide\"'"
        _ = Process.launchedProcess(launchPath: "/bin/bash", arguments: ["-c", script])
    }
}

// MARK: - Touchpad Preview View

final class TouchpadPreviewView: NSView {
    var config: AppConfig = AppConfig() {
        didSet { needsDisplay = true }
    }

    override func draw(_ dirtyRect: NSRect) {
        super.draw(dirtyRect)

        guard let ctx = NSGraphicsContext.current?.cgContext else { return }

        let padWidth: CGFloat = 300
        let padHeight: CGFloat = 40
        let padX = (bounds.width - padWidth) / 2
        let padY = (bounds.height - padHeight) / 2 + 10
        let padRect = CGRect(x: padX, y: padY, width: padWidth, height: padHeight)
        let radius: CGFloat = 8

        // Pad background
        ctx.setFillColor(NSColor.controlBackgroundColor.cgColor)
        ctx.addPath(roundRect(padRect, radius: radius))
        ctx.fillPath()
        ctx.setStrokeColor(NSColor.separatorColor.cgColor)
        ctx.setLineWidth(1)
        ctx.addPath(roundRect(padRect, radius: radius))
        ctx.strokePath()

        let zoneScale = CGFloat(min(2.0, max(0.5, config.gestureZoneSize)))
        let edgeWidth = padWidth * CGFloat(min(0.5, max(0.025, config.edgeWidth * Double(zoneScale))))
        let stripHeight: CGFloat = 8
        let onColor = NSColor.controlAccentColor.cgColor
        let offColor = NSColor.quaternaryLabelColor.cgColor

        // Top strip (action picker)
        let topRect = CGRect(
            x: padX + radius,
            y: padY + padHeight - stripHeight - 2,
            width: padWidth - radius * 2,
            height: stripHeight
        )
        ctx.setFillColor(config.topActionsEnabled ? onColor : offColor)
        ctx.addPath(roundRect(topRect, radius: stripHeight / 2))
        ctx.fillPath()

        // Left edge
        let leftRect = CGRect(
            x: padX + 2,
            y: padY + 2,
            width: edgeWidth,
            height: padHeight - stripHeight - 4
        )
        ctx.setFillColor(config.enabled ? onColor : offColor)
        ctx.fill(leftRect)

        // Right edge
        let rightRect = CGRect(
            x: padX + padWidth - edgeWidth - 2,
            y: padY + 2,
            width: edgeWidth,
            height: padHeight - stripHeight - 4
        )
        ctx.fill(rightRect)

        // Labels
        let attrs: [NSAttributedString.Key: Any] = [
            .font: NSFont.systemFont(ofSize: 10),
            .foregroundColor: NSColor.secondaryLabelColor
        ]

        let leftLabel = config.swapSides ? "Volume" : "Brightness"
        let rightLabel = config.swapSides ? "Brightness" : "Volume"

        (leftLabel as NSString).draw(
            at: CGPoint(x: padX - 20, y: padY - 22),
            withAttributes: attrs
        )
        (rightLabel as NSString).draw(
            at: CGPoint(x: padX + padWidth - 40, y: padY - 22),
            withAttributes: attrs
        )
        ("Quick Actions" as NSString).draw(
            at: CGPoint(x: padX + padWidth/2 - 40, y: padY + padHeight + 4),
            withAttributes: attrs
        )
    }

    private func roundRect(_ rect: CGRect, radius: CGFloat) -> CGPath {
        let path = CGMutablePath()
        path.addRoundedRect(in: rect, cornerWidth: radius, cornerHeight: radius)
        return path
    }
}