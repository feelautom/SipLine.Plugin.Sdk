using SipLine.Plugin.Sdk.Models;

namespace SipLine.Plugin.Sdk
{
    /// <summary>
    /// SIP interface exposed to plugins.
    /// Provides read-only access to call information and events.
    /// </summary>
    public interface IPluginSipService
    {
        #region Events

        /// <summary>Incoming call received</summary>
        event Action<CallInfo>? OnCallIncoming;

        /// <summary>Outgoing call initiated</summary>
        event Action<CallInfo>? OnCallOutgoing;

        /// <summary>Call answered (incoming or outgoing)</summary>
        event Action<CallInfo>? OnCallAnswered;

        /// <summary>Call ended</summary>
        event Action<CallEndedInfo>? OnCallEnded;

        /// <summary>Call placed on hold</summary>
        event Action<CallInfo>? OnCallHeld;

        /// <summary>Call resumed from hold</summary>
        event Action<CallInfo>? OnCallResumed;

        /// <summary>DTMF digit received</summary>
        event Action<DtmfInfo>? OnDtmfReceived;

        /// <summary>SIP registration status changed</summary>
        event Action<RegistrationStatus>? OnRegistrationChanged;

        /// <summary>Do Not Disturb state changed</summary>
        event Action<bool>? OnDndChanged;

        /// <summary>
        /// Real-time audio frame received during an active call.
        /// Requires feature: telephony.audio_stream.
        /// Frames are PCM 16-bit, mono, 8000 Hz, typically 20ms (160 samples).
        /// </summary>
        event Action<AudioFrame>? OnAudioFrameReceived;

        #endregion

        #region Current State

        /// <summary>Current registration status</summary>
        RegistrationStatus RegistrationStatus { get; }

        /// <summary>Indicates if a call is currently active</summary>
        bool IsInCall { get; }

        /// <summary>Active call information (null if no active call)</summary>
        CallInfo? CurrentCall { get; }

        /// <summary>User's SIP extension/number</summary>
        string? SipUser { get; }

        /// <summary>Do Not Disturb state. When true, incoming calls are rejected, unless <see cref="ForwardsCallInDnd"/> or <see cref="TakesCallInDnd"/> takes them.</summary>
        bool IsDndEnabled { get; set; }

        /// <summary>
        /// Lets a plugin that answers by itself, like an answering machine, take the calls that arrive during Do Not Disturb.
        /// SipLine gives the caller's number; return true to take the call. It is then announced by
        /// <see cref="OnCallIncoming"/>, without ringing on the computer, and refused if it is not answered within 20 seconds.
        /// Nothing on the computer shows such a call, so its microphone and loudspeaker stay closed: hold the line within 5
        /// seconds of the answer, and SipLine hangs up as soon as you give it back.
        /// Answer quickly and without waiting: the caller has not heard any ringing yet. Set it to null, the default, to leave
        /// these calls refused, and when your plugin shuts down. Requires feature: telephony.answer_call. SDK 1.5.0; ignored by an earlier SipLine.
        /// </summary>
        Func<string, bool>? TakesCallInDnd { get => null; set { } }

        /// <summary>
        /// Lets a plugin send to another number the calls that arrive during Do Not Disturb. SipLine gives the caller's number;
        /// return the destination, or null to leave the call to <see cref="TakesCallInDnd"/> and to the usual refusal. SipLine
        /// then answers without ringing, transfers, waits for the result and writes it in the history: your plugin has nothing
        /// else to do, and no event announces the call. The operator may charge the call to the destination.
        /// The destination is a telephone number: digits, an optional leading plus sign, and spaces, dots, dashes or
        /// parentheses. Anything else, the number of the caller and the one of this line are ignored.
        /// Answer quickly and without waiting. Set it to null, the default, when your plugin shuts down.
        /// Requires feature: telephony.answer_call. SDK 1.6.0; ignored by an earlier SipLine.
        /// </summary>
        Func<string, string?>? ForwardsCallInDnd { get => null; set { } }

        #endregion

        #region Actions

        /// <summary>
        /// Initiates an outgoing call.
        /// </summary>
        /// <param name="destination">Target phone number or extension</param>
        /// <returns>True if the call request was successfully initiated</returns>
        Task<bool> MakeCallAsync(string destination);

        /// <summary>
        /// Sends a DTMF digit during an active call.
        /// </summary>
        /// <param name="digit">Digit to send (0-9, *, #)</param>
        void SendDtmf(char digit);

        /// <summary>
        /// Terminates a specific call.
        /// </summary>
        /// <param name="callId">ID of the call to hang up</param>
        Task HangupCallAsync(string callId);

        /// <summary>
        /// Places a call on hold or resumes it.
        /// </summary>
        /// <param name="callId">ID of the call</param>
        /// <param name="hold">True to hold, false to resume</param>
        Task SetHoldAsync(string callId, bool hold);

        /// <summary>
        /// Transfers a call to another destination (Blind Transfer). The call ends in SipLine once the new party is connected;
        /// a transfer that fails keeps it.
        /// </summary>
        /// <param name="callId">ID of the call to transfer</param>
        /// <param name="destination">Target number or extension</param>
        /// <returns>A task completed at the end of the transfer: a little more than 2 minutes at most, while the new party rings.</returns>
        Task TransferCallAsync(string callId, string destination);

        /// <summary>
        /// Answers an incoming call programmatically.
        /// Requires feature: telephony.answer_call.
        /// </summary>
        /// <param name="callId">ID of the incoming call to answer</param>
        /// <exception cref="InvalidOperationException">
        /// The call was not answered by this request: the user or another plugin answered first, the call is over, or the
        /// answer failed. The plugin must not act as if it had the line. Thrown since SDK 1.5.0.
        /// </exception>
        Task AnswerCallAsync(string callId);

        /// <summary>
        /// Sends a PCM audio frame into an active call (e.g. TTS playback).
        /// Requires feature: telephony.send_audio.
        /// Audio must be PCM 16-bit, mono, 8000 Hz.
        /// </summary>
        /// <param name="callId">ID of the active call</param>
        /// <param name="frame">Audio frame to inject</param>
        Task SendAudioFrameAsync(string callId, AudioFrame frame);

        /// <summary>
        /// Starts streaming audio frames to the plugin for the given call.
        /// Once started, OnAudioFrameReceived will fire for each frame.
        /// Requires feature: telephony.audio_stream.
        /// </summary>
        /// <param name="callId">ID of the active call</param>
        Task StartAudioStreamAsync(string callId);

        /// <summary>
        /// Stops streaming audio frames for the given call.
        /// </summary>
        /// <param name="callId">ID of the active call</param>
        Task StopAudioStreamAsync(string callId);

        #endregion
    }

    /// <summary>
    /// Detailed call information
    /// </summary>
    public sealed class CallInfo
    {
        /// <summary>Unique call identifier</summary>
        public string CallId { get; set; } = "";

        /// <summary>Caller's phone number</summary>
        public string CallerNumber { get; set; } = "";

        /// <summary>Caller's display name (if available)</summary>
        public string? CallerName { get; set; }

        /// <summary>Called phone number</summary>
        public string CalleeNumber { get; set; } = "";

        /// <summary>Call direction</summary>
        public CallDirection Direction { get; set; }

        /// <summary>Call start time</summary>
        public DateTime StartTime { get; set; }

        /// <summary>Indicates if the call is on hold</summary>
        public bool IsOnHold { get; set; }

        /// <summary>Indicates if the call is being recorded</summary>
        public bool IsRecording { get; set; }
    }

    /// <summary>
    /// Information about a finished call
    /// </summary>
    public sealed class CallEndedInfo
    {
        /// <summary>Final call information</summary>
        public CallInfo Call { get; set; } = new();

        /// <summary>Total call duration</summary>
        public TimeSpan Duration { get; set; }

        /// <summary>Reason for call termination</summary>
        public CallEndReason Reason { get; set; }

        /// <summary>SIP termination code (e.g., 200, 486, 603)</summary>
        public int? SipCode { get; set; }
    }

    /// <summary>
    /// DTMF signal information
    /// </summary>
    public sealed class DtmfInfo
    {
        /// <summary>Pressed digit</summary>
        public char Digit { get; set; }

        /// <summary>Duration in milliseconds</summary>
        public int DurationMs { get; set; }

        /// <summary>Associated call ID</summary>
        public string CallId { get; set; } = "";
    }

    /// <summary>
    /// Call direction
    /// </summary>
    public enum CallDirection
    {
        Incoming,
        Outgoing
    }

    /// <summary>
    /// Reason for call termination
    /// </summary>
    public enum CallEndReason
    {
        /// <summary>Hung up normally</summary>
        Normal,
        /// <summary>Recipient was busy</summary>
        Busy,
        /// <summary>No answer from recipient</summary>
        NoAnswer,
        /// <summary>Call was rejected</summary>
        Rejected,
        /// <summary>Network or server error</summary>
        NetworkError,
        /// <summary>Cancelled by caller</summary>
        Cancelled,
        /// <summary>Other reason</summary>
        Other
    }

    /// <summary>
    /// SIP Registration status
    /// </summary>
    public enum RegistrationStatus
    {
        /// <summary>Not registered</summary>
        Unregistered,
        /// <summary>Registration in progress</summary>
        Registering,
        /// <summary>Successfully registered</summary>
        Registered,
        /// <summary>Registration failed</summary>
        Failed
    }
}
