# State and compatibility

An unreleased reservation occupies one slot irrespective of outcome certainty. Saturation is decided in the reservation transaction. A positive capacity limit and the number of active reservations are sufficient for this decision.

The cancellation projection contains local request state and a Boolean derived from presence of a persisted cancellation timestamp. No row means the request is missing. It carries no input, binding, invocation evidence or permission to send. The full public snapshot retains its independent projection. All existing persisted columns, ordinals and transitions remain current.
