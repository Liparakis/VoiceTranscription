# Scheduler Roadmap Note

The current scheduler is primarily duration/class-driven: it reacts to short, medium, long, and yap speech shapes.

Later work should upgrade scheduling decisions to account for payload size and payload type, not just utterance duration. The scheduler should eventually consider:

- PCM byte length and effective sample count
- partial window size versus full-chunk size
- backend-specific cost differences such as CPU versus Vulkan
- class-specific payload budgets for partial and final requests

That upgrade should happen before deeper worker concurrency work so scheduling policy reflects actual inference cost, not only speech duration.
