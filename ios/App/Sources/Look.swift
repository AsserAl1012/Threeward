import SwiftUI

// How the app looks: brass on near-black, like the website and the Windows app. The colours are in
// Assets.xcassets. Brass is the accent colour there, so links and pictures take it by themselves.

/// The main button of a screen: dark letters on brass. Apple's own has white ones, which are hard to read on it.
struct MainButton: ButtonStyle {
    @Environment(\.isEnabled) private var isEnabled

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .multilineTextAlignment(.center)
            .fontWeight(.semibold)
            .padding(.horizontal, 20)
            .padding(.vertical, 12)
            .foregroundStyle(isEnabled ? Color("Void") : .secondary)
            .background(isEnabled ? Color.accentColor : Color("Raised"), in: RoundedRectangle(cornerRadius: 12))
            .opacity(configuration.isPressed ? 0.6 : 1)
    }
}

/// Every other button: only its words or its picture, with room around it for a thumb.
struct QuietButton: ButtonStyle {
    @Environment(\.isEnabled) private var isEnabled

    func makeBody(configuration: Configuration) -> some View {
        configuration.label
            .multilineTextAlignment(.center)
            .foregroundStyle(!isEnabled ? Color.secondary : configuration.role == .destructive ? .red : .accentColor)
            .frame(minWidth: 44, minHeight: 44)
            .contentShape(Rectangle())
            .opacity(configuration.isPressed ? 0.6 : 1)
    }
}

extension View {
    /// A list on the app's own background instead of Apple's black.
    func onVoid() -> some View {
        scrollContentBackground(.hidden).background(Color("Void"))
    }

    /// The box around something to type in, or around a message on top of other text.
    func box() -> some View {
        padding(10)
            .background(Color("Raised"), in: RoundedRectangle(cornerRadius: 12))
            .overlay(RoundedRectangle(cornerRadius: 12).stroke(Color.secondary.opacity(0.6)))
    }
}
