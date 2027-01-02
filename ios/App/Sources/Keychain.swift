import Foundation
import LocalAuthentication
import PassVaultKit
import Security

/// The master key behind Face ID, or Touch ID on an iPhone with a home button.
///
/// The PIN needs nothing in here: PinKey keeps its own file.
enum Keychain {
    private static let item: [String: Any] = [
        kSecClass as String: kSecClassGenericPassword,
        kSecAttrService as String: "io.github.asseral1012.threeward",
        kSecAttrAccount as String: "master-key",
        kSecAttrSynchronizable as String: false,
    ]

    /// What this iPhone calls it, and whether it is set up and allowed right now.
    static func biometry() -> (name: String, isReady: Bool) {
        let context = LAContext()
        // Asked first: only after this does biometryType say which one there is, whatever the answer was.
        let isReady = context.canEvaluatePolicy(.deviceOwnerAuthenticationWithBiometrics, error: nil)
        return (context.biometryType == .touchID ? "Touch ID" : "Face ID", isReady)
    }

    /// Asks for the face or the finger. Nil when the person pressed Cancel.
    static func ask() async throws -> LAContext? {
        let context = LAContext()
        // No button for the phone's own passcode: that never opens the vault.
        context.localizedFallbackTitle = ""
        do {
            _ = try await context.evaluatePolicy(.deviceOwnerAuthenticationWithBiometrics, localizedReason: "Open your vault")
            return context
        } catch LAError.userCancel, LAError.systemCancel, LAError.appCancel {
            return nil
        } catch {
            throw PhoneError("\(biometry().name) did not work. Use another way in. (\(error.localizedDescription))")
        }
    }

    /// `.biometryCurrentSet` means the item dies if a new face or fingerprint is enrolled.
    /// Someone adding their own face to your unlocked phone does not get your vault - they
    /// would still need the PIN or the 12 words.
    ///
    /// `WhenPasscodeSetThisDeviceOnly` means it never leaves this phone and never reaches a
    /// backup or iCloud.
    static func saveMasterKey(_ key: Data) throws {
        forgetMasterKey()

        guard let access = SecAccessControlCreateWithFlags(
            nil, kSecAttrAccessibleWhenPasscodeSetThisDeviceOnly, .biometryCurrentSet, nil
        ) else {
            throw PhoneError("\(biometry().name) could not be turned on.")
        }

        var query = item
        query[kSecValueData as String] = key
        query[kSecAttrAccessControl as String] = access

        let status = SecItemAdd(query as CFDictionary, nil)
        guard status == errSecSuccess else {
            throw PhoneError("\(biometry().name) could not be turned on (code \(status)).")
        }
    }

    /// Nil when the person pressed Cancel.
    static func loadMasterKey() async throws -> Data? {
        // The Keychain takes this answer and does not ask again. It still checks it for itself, so skipping
        // the question gets nobody the key.
        guard let context = try await ask() else { return nil }

        var query = item
        query[kSecReturnData as String] = true
        query[kSecUseAuthenticationContext as String] = context

        var found: CFTypeRef?
        let status = SecItemCopyMatching(query as CFDictionary, &found)

        switch status {
        case errSecSuccess:
            return found as? Data
        case errSecItemNotFound:
            // We only got here because the item existed. Its key was destroyed, which means
            // a face or fingerprint was added or reset. Clear the dead row so we stop
            // offering a button that can never work again.
            forgetMasterKey()
            throw PhoneError("The faces or fingerprints on this phone have changed, so \(biometry().name) no longer opens your vault. "
                + "Use your 12 words, then turn it on again.")
        default:
            throw PhoneError("\(biometry().name) did not work (code \(status)). Use another way in.")
        }
    }

    static var hasMasterKey: Bool {
        // Must not bring up Face ID just to find out whether the item is there.
        let context = LAContext()
        context.interactionNotAllowed = true

        var query = item
        query[kSecUseAuthenticationContext as String] = context

        let status = SecItemCopyMatching(query as CFDictionary, nil)
        return status == errSecSuccess || status == errSecInteractionNotAllowed
    }

    static func forgetMasterKey() {
        SecItemDelete(item as CFDictionary)
    }
}
