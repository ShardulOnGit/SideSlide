import Foundation
import CoreAudio
import AudioToolbox

// MARK: - Audio Manager

/// Unified audio control for volume and microphone mute via CoreAudio.
/// Replaces fragile AppleScript/osascript calls with direct system APIs.
final class AudioManager {
    static let shared = AudioManager()

    private var defaultOutputDevice: AudioDeviceID = kAudioObjectUnknown
    private var defaultInputDevice: AudioDeviceID = kAudioObjectUnknown
    private var outputVolumeListener: AudioObjectPropertyListenerBlock?
    private var inputMuteListener: AudioObjectPropertyListenerBlock?

    private init() {
        refreshDefaultDevices()
        setupListeners()
    }

    deinit {
        removeListeners()
    }

    // MARK: - Device Management

    /// Re-query default input/output devices (e.g., after user changes selection in System Settings).
    func refreshDefaultDevices() {
        var address = AudioObjectPropertyAddress(
            mSelector: kAudioHardwarePropertyDefaultOutputDevice,
            mScope: kAudioObjectPropertyScopeGlobal,
            mElement: kAudioObjectPropertyElementMain
        )
        var deviceID: AudioDeviceID = kAudioObjectUnknown
        var size = UInt32(MemoryLayout<AudioDeviceID>.size)
        _ = AudioObjectGetPropertyData(AudioObjectID(kAudioObjectSystemObject), &address, 0, nil, &size, &deviceID)
        defaultOutputDevice = deviceID

        address.mSelector = kAudioHardwarePropertyDefaultInputDevice
        _ = AudioObjectGetPropertyData(AudioObjectID(kAudioObjectSystemObject), &address, 0, nil, &size, &deviceID)
        defaultInputDevice = deviceID

        print("AudioManager: output=\(defaultOutputDevice), input=\(defaultInputDevice)")
    }

    private func setupListeners() {
        // Listen for default device changes
        var address = AudioObjectPropertyAddress(
            mSelector: kAudioHardwarePropertyDefaultOutputDevice,
            mScope: kAudioObjectPropertyScopeGlobal,
            mElement: kAudioObjectPropertyElementMain
        )
        outputVolumeListener = { [weak self] _, _ in
            self?.refreshDefaultDevices()
        }
        _ = AudioObjectAddPropertyListenerBlock(AudioObjectID(kAudioObjectSystemObject), &address, DispatchQueue.main, outputVolumeListener!)

        address.mSelector = kAudioHardwarePropertyDefaultInputDevice
        inputMuteListener = { [weak self] _, _ in
            self?.refreshDefaultDevices()
        }
        _ = AudioObjectAddPropertyListenerBlock(AudioObjectID(kAudioObjectSystemObject), &address, DispatchQueue.main, inputMuteListener!)
    }

    private func removeListeners() {
        if let listener = outputVolumeListener {
            var address = AudioObjectPropertyAddress(
                mSelector: kAudioHardwarePropertyDefaultOutputDevice,
                mScope: kAudioObjectPropertyScopeGlobal,
                mElement: kAudioObjectPropertyElementMain
            )
            AudioObjectRemovePropertyListenerBlock(AudioObjectID(kAudioObjectSystemObject), &address, DispatchQueue.main, listener)
        }
        if let listener = inputMuteListener {
            var address = AudioObjectPropertyAddress(
                mSelector: kAudioHardwarePropertyDefaultInputDevice,
                mScope: kAudioObjectPropertyScopeGlobal,
                mElement: kAudioObjectPropertyElementMain
            )
            AudioObjectRemovePropertyListenerBlock(AudioObjectID(kAudioObjectSystemObject), &address, DispatchQueue.main, listener)
        }
    }

    // MARK: - Volume Control (Output)

    /// Get master output volume (0.0–1.0).
    func getOutputVolume() -> Double {
        guard defaultOutputDevice != kAudioObjectUnknown else { return 0.5 }
        var address = AudioObjectPropertyAddress(
            mSelector: kAudioHardwareServiceDeviceProperty_VirtualMainVolume,
            mScope: kAudioDevicePropertyScopeOutput,
            mElement: kAudioObjectPropertyElementMain
        )
        var volume: Float32 = 0.5
        var size = UInt32(MemoryLayout<Float32>.size)
        let status = AudioObjectGetPropertyData(defaultOutputDevice, &address, 0, nil, &size, &volume)
        return status == noErr ? Double(volume) : 0.5
    }

    /// Set master output volume (0.0–1.0).
    func setOutputVolume(_ value: Double) {
        guard defaultOutputDevice != kAudioObjectUnknown else { return }
        var clamped = Float32(max(0.0, min(1.0, value)))
        var address = AudioObjectPropertyAddress(
            mSelector: kAudioHardwareServiceDeviceProperty_VirtualMainVolume,
            mScope: kAudioDevicePropertyScopeOutput,
            mElement: kAudioObjectPropertyElementMain
        )
        _ = AudioObjectSetPropertyData(defaultOutputDevice, &address, 0, nil, UInt32(MemoryLayout<Float32>.size), &clamped)
    }

    /// Adjust output volume by delta (-1.0 to 1.0).
    func adjustOutputVolume(by delta: Double) {
        let current = getOutputVolume()
        let newValue = max(0.0, min(1.0, current + delta))
        setOutputVolume(newValue)
    }

    /// Get output mute state.
    func getOutputMute() -> Bool {
        guard defaultOutputDevice != kAudioObjectUnknown else { return false }
        var address = AudioObjectPropertyAddress(
            mSelector: kAudioDevicePropertyMute,
            mScope: kAudioDevicePropertyScopeOutput,
            mElement: kAudioObjectPropertyElementMain
        )
        var mute: UInt32 = 0
        var size = UInt32(MemoryLayout<UInt32>.size)
        let status = AudioObjectGetPropertyData(defaultOutputDevice, &address, 0, nil, &size, &mute)
        return status == noErr ? mute != 0 : false
    }

    /// Set output mute state.
    func setOutputMute(_ muted: Bool) {
        guard defaultOutputDevice != kAudioObjectUnknown else { return }
        var address = AudioObjectPropertyAddress(
            mSelector: kAudioDevicePropertyMute,
            mScope: kAudioDevicePropertyScopeOutput,
            mElement: kAudioObjectPropertyElementMain
        )
        var mute: UInt32 = muted ? 1 : 0
        _ = AudioObjectSetPropertyData(defaultOutputDevice, &address, 0, nil, UInt32(MemoryLayout<UInt32>.size), &mute)
    }

    // MARK: - Microphone Mute (Input)

    /// Get input mute state (0.0–1.0 where 0 = muted, 1 = unmuted).
    func getInputMute() -> Bool {
        guard defaultInputDevice != kAudioObjectUnknown else { return false }
        var address = AudioObjectPropertyAddress(
            mSelector: kAudioDevicePropertyMute,
            mScope: kAudioDevicePropertyScopeInput,
            mElement: kAudioObjectPropertyElementMain
        )
        var mute: UInt32 = 0
        var size = UInt32(MemoryLayout<UInt32>.size)
        let status = AudioObjectGetPropertyData(defaultInputDevice, &address, 0, nil, &size, &mute)
        return status == noErr ? mute != 0 : false
    }

    /// Set input mute state.
    func setInputMute(_ muted: Bool) {
        guard defaultInputDevice != kAudioObjectUnknown else { return }
        var address = AudioObjectPropertyAddress(
            mSelector: kAudioDevicePropertyMute,
            mScope: kAudioDevicePropertyScopeInput,
            mElement: kAudioObjectPropertyElementMain
        )
        var mute: UInt32 = muted ? 1 : 0
        _ = AudioObjectSetPropertyData(defaultInputDevice, &address, 0, nil, UInt32(MemoryLayout<UInt32>.size), &mute)
    }

    /// Toggle input mute.
    func toggleInputMute() {
        let currentlyMuted = getInputMute()
        setInputMute(!currentlyMuted)
    }

    /// Get input volume (0.0–1.0).
    func getInputVolume() -> Double {
        guard defaultInputDevice != kAudioObjectUnknown else { return 0.5 }
        var address = AudioObjectPropertyAddress(
            mSelector: kAudioHardwareServiceDeviceProperty_VirtualMainVolume,
            mScope: kAudioDevicePropertyScopeInput,
            mElement: kAudioObjectPropertyElementMain
        )
        var volume: Float32 = 0.5
        var size = UInt32(MemoryLayout<Float32>.size)
        let status = AudioObjectGetPropertyData(defaultInputDevice, &address, 0, nil, &size, &volume)
        return status == noErr ? Double(volume) : 0.5
    }
}