import Cocoa

// MARK: - Picker Window (Top-strip action picker)

final class PickerWindow: NSWindow {
    private let config: AppConfig
    private let actions: [QuickAction]
    private var selectedIndex = 0
    private var collectionView: NSCollectionView!
    private let cellIdentifier = NSUserInterfaceItemIdentifier("ActionCell")

    var selectedAction: QuickAction? {
        guard selectedIndex >= 0 && selectedIndex < actions.count else { return nil }
        return actions[selectedIndex]
    }

    init(config: AppConfig, actions: [QuickAction]) {
        self.config = config
        self.actions = actions.isEmpty ? [.none] : actions

        super.init(
            contentRect: NSRect(x: 0, y: 0, width: 480, height: 80),
            styleMask: [.borderless],
            backing: .buffered,
            defer: false
        )

        isOpaque = false
        backgroundColor = .clear
        hasShadow = true
        level = .floating
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]

        setupUI()
    }

    private func setupUI() {
        let flowLayout = NSCollectionViewFlowLayout()
        flowLayout.scrollDirection = .horizontal
        flowLayout.minimumInteritemSpacing = 8
        flowLayout.minimumLineSpacing = 8
        flowLayout.sectionInset = NSEdgeInsets(top: 8, left: 12, bottom: 8, right: 12)
        flowLayout.itemSize = NSSize(width: 72, height: 64)

        collectionView = NSCollectionView(frame: .zero)
        collectionView.collectionViewLayout = flowLayout
        collectionView.isSelectable = true
        collectionView.allowsMultipleSelection = false
        collectionView.backgroundColors = [.clear]
        collectionView.register(ActionCell.self, forItemWithIdentifier: cellIdentifier)
        collectionView.dataSource = self
        collectionView.delegate = self

        let visualEffect = NSVisualEffectView()
        visualEffect.material = .hudWindow
        visualEffect.blendingMode = .behindWindow
        visualEffect.state = .active
        visualEffect.wantsLayer = true
        visualEffect.layer?.cornerRadius = 12
        visualEffect.layer?.masksToBounds = true

        contentView = visualEffect
        visualEffect.addSubview(collectionView)
        collectionView.translatesAutoresizingMaskIntoConstraints = false
        NSLayoutConstraint.activate([
            collectionView.leadingAnchor.constraint(equalTo: visualEffect.leadingAnchor),
            collectionView.trailingAnchor.constraint(equalTo: visualEffect.trailingAnchor),
            collectionView.topAnchor.constraint(equalTo: visualEffect.topAnchor),
            collectionView.bottomAnchor.constraint(equalTo: visualEffect.bottomAnchor)
        ])

        // Select first item
        collectionView.selectItems(at: [IndexPath(item: 0, section: 0)], scrollPosition: .centeredHorizontally)
    }

    func show(at point: CGPoint) {
        var frame = self.frame
        let screenFrame = NSScreen.main?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1920, height: 1080)

        // Center horizontally, position at top
        frame.origin.x = (screenFrame.width - frame.width) / 2
        frame.origin.y = screenFrame.maxY - frame.height - 20
        setFrame(frame, display: true)

        makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
    }

    override func keyDown(with event: NSEvent) {
        switch event.keyCode {
        case 123: // Left arrow
            moveSelection(-1)
        case 124: // Right arrow
            moveSelection(1)
        case 36: // Return
            close()
        case 53: // Escape
            selectedIndex = -1
            close()
        default:
            super.keyDown(with: event)
        }
    }

    private func moveSelection(_ delta: Int) {
        let newIndex = max(0, min(actions.count - 1, selectedIndex + delta))
        if newIndex != selectedIndex {
            selectedIndex = newIndex
            collectionView.selectItems(at: [IndexPath(item: newIndex, section: 0)], scrollPosition: .centeredHorizontally)
            HapticFeedbackManager.shared.pickerSelectionChanged()
        }
    }
}

// MARK: - Collection View Data Source & Delegate

extension PickerWindow: NSCollectionViewDataSource, NSCollectionViewDelegate {
    func collectionView(_ collectionView: NSCollectionView, numberOfItemsInSection section: Int) -> Int {
        return actions.count
    }

    func collectionView(_ collectionView: NSCollectionView, itemForRepresentedObjectAt indexPath: IndexPath) -> NSCollectionViewItem {
        let cell = collectionView.makeItem(withIdentifier: cellIdentifier, for: indexPath) as! ActionCell
        cell.configure(with: actions[indexPath.item])
        return cell
    }

    func collectionView(_ collectionView: NSCollectionView, didSelectItemsAt indexPaths: Set<IndexPath>) {
        if let index = indexPaths.first?.item {
            selectedIndex = index
            HapticFeedbackManager.shared.pickerSelectionChanged()
        }
    }
}

// MARK: - Action Cell

final class ActionCell: NSCollectionViewItem {
    private let iconView = NSImageView()
    private let label = NSTextField(labelWithString: "")

    override func loadView() {
        view = NSView()
        view.wantsLayer = true
        view.layer?.cornerRadius = 8

        iconView.imageScaling = .scaleProportionallyUpOrDown
        iconView.translatesAutoresizingMaskIntoConstraints = false
        view.addSubview(iconView)

        label.font = .systemFont(ofSize: 10, weight: .medium)
        label.alignment = .center
        label.lineBreakMode = .byTruncatingTail
        label.translatesAutoresizingMaskIntoConstraints = false
        view.addSubview(label)

        NSLayoutConstraint.activate([
            iconView.centerXAnchor.constraint(equalTo: view.centerXAnchor),
            iconView.topAnchor.constraint(equalTo: view.topAnchor, constant: 8),
            iconView.widthAnchor.constraint(equalToConstant: 28),
            iconView.heightAnchor.constraint(equalToConstant: 28),

            label.leadingAnchor.constraint(equalTo: view.leadingAnchor, constant: 4),
            label.trailingAnchor.constraint(equalTo: view.trailingAnchor, constant: -4),
            label.topAnchor.constraint(equalTo: iconView.bottomAnchor, constant: 4),
            label.bottomAnchor.constraint(lessThanOrEqualTo: view.bottomAnchor, constant: -4)
        ])
    }

    func configure(with action: QuickAction) {
        iconView.image = NSImage(systemSymbolName: action.symbol, accessibilityDescription: action.label)
        iconView.contentTintColor = .labelColor
        label.stringValue = action.label
    }

    override var isSelected: Bool {
        didSet {
            view.layer?.backgroundColor = isSelected ? NSColor.controlAccentColor.withAlphaComponent(0.2).cgColor : NSColor.clear.cgColor
        }
    }
}