# Answers

Write each answer under the block with the same id. Decision first, then reasoning. Do not copy the scenario back; use its figures and constraints.

---

## Q01
*About 200 words.*

I would first review the execution plan and the table statistics. There has been no deployment, so I would want to determine whether data volume has changed, whether statistics are outdated, or whether there is a parameter sniffing issue. I would also focus on the customers with more than 200,000 orders, since the problem appears to be concentrated there.

The only existing index is on `customer_id`, but the query also filters by status and sorts by `created_at` in descending order. That makes me suspect SQL Server is performing expensive sorting operations or excessive reads for customers with large order volumes. My leading candidate would be a composite index that matches the actual access pattern.

With a customer demo approaching and only three developers available, I would postpone any major redesign of the screen, architectural changes, or table partitioning. Those may be valid long-term options, but they are unlikely to solve a problem that appeared this week.

I would also check whether a maintenance job failed, whether there has been abnormal data growth, or whether database statistics changed over the weekend.

I would change my approach if I discovered that the delay is not occurring inside SQL Server but elsewhere, such as in the application layer, the network, or an external dependency. In that case, I would focus efforts on the actual bottleneck.

---

## Q02
*Write the message itself, 120-200 words.*

Director,

Since 2:10 PM today, we have been seeing failures in approximately 35% of document uploads performed by field users. This issue could affect the payroll process that depends on those documents and is due on Friday at 5:00 PM.

We have not yet confirmed the root cause, although our leading hypothesis is a storage capacity limitation. The team is currently validating that assumption.

At the same time, we are preparing a mitigation through a configuration change that can be applied in approximately one hour. If our hypothesis is correct, this action should significantly reduce or eliminate the upload failures without requiring further intervention.

If the problem is not resolved through that change, we will escalate a capacity increase request to the infrastructure team. That process typically takes one business day, which means there is still uncertainty around the final recovery time.

Our next update will be provided as soon as we confirm the root cause and understand the outcome of the mitigation effort. We are treating this issue as a high-priority incident and are actively working toward resolution.

---

## Q03
*About 250 words.*

I would choose a modular monolith built on ASP.NET Core. The team is relatively small, most of the data is relational, and only two areas are changing frequently. Starting with microservices would increase operational overhead, deployment complexity, and observability requirements without providing enough value before the launch.

I would organize the application around business domains, paying special attention to pricing rules and document generation since those areas change most frequently. I would define clear boundaries so they could eventually be extracted into separate services if future requirements justify it.

I would implement a secure API layer with authentication, rate limiting, centralized logging, and monitoring. The 99.9% availability target would be supported through the managed cloud platform, automated deployments, infrastructure redundancy, and a highly available database setup.

I would deliberately give up the flexibility of a full microservices architecture at this stage. I would also avoid introducing CQRS, event sourcing, or complex messaging platforms unless a specific problem justifies them.

My goal would be to keep the architecture understandable and maintainable for a six-person development team while meeting the reliability requirements.

I would reconsider the decision if the partners required independent scaling patterns, if certain domains experienced vastly different workloads, or if the organization grew significantly. In those situations, separating some business capabilities into independent services could become worthwhile.

---

## Q04
*About 200-250 words.*

The biggest problem is that business logic is duplicated and spread across multiple layers. Discount calculations exist in both the backend and frontend, and they have already caused production defects. Every change increases the risk of inconsistencies.

My first step would be to establish the backend as the single source of truth for discount calculations. I would extract that logic from the large `OrderService` into focused components dedicated to business rules. The current service is handling validation, business logic, persistence, external integrations, and email delivery, which makes it difficult to maintain and test.

On the Angular side, I would remove any discount calculations that duplicate backend behavior. The frontend should present data, handle user interaction, and perform simple validation, but critical business rules should reside on the server.

I would also gradually split the large `OrderPageComponent` into smaller components and services with clear responsibilities. That would improve maintainability and make testing easier.

One issue I would intentionally leave unresolved for now is the sheer size of the Angular component. While it is not ideal, the duplicated discount logic has a much more direct impact on production quality and business risk.

I would change my approach if there were strong performance requirements or offline capabilities that genuinely required part of the discount logic to be executed on the client side.

---

## Q05
*About 250 words.*

My first question to the Product Owner would be what they actually mean by “upload functionality” in the sprint review. I need to understand the minimum outcome that provides value and satisfies stakeholder expectations.

The story is too large and too ambiguous to fit comfortably into an eight-day sprint. I would split it into smaller deliverables. The first part would focus on basic document upload, secure storage, user confirmation, and simple tracking of uploaded files. More advanced concerns such as malware scanning, approval workflows, detailed validation rules, and sophisticated error-handling could be addressed later.

I would commit only to the first slice because it appears achievable within the team's capacity and reduces delivery risk. Attempting to solve every undefined requirement in a single sprint would make failure much more likely.

For acceptance criteria, I would require that a supplier can select a supported file, upload it successfully, see a confirmation message, and have the document associated with their registration process. Upload failures should produce clear and understandable feedback.

I would postpone discussions around approval workflows until a basic upload process exists. I would also avoid committing to security or compliance features that have not yet been defined.

I would change the plan if mandatory requirements such as malware scanning or regulatory controls turned out to be essential for the initial release.

---

## Q06
*About 200-250 words.*

I would begin by investigating the integration introduced two weeks ago. The growing thread count, socket-related errors, and highly variable partner response times strongly suggest that the external dependency is contributing to the issue.

My first task would be to review how HTTP calls are implemented. I would look for synchronous operations, incorrect `HttpClient` usage, excessive timeouts, or missing concurrency limits. While I would also examine the new mapping layer, the available evidence points more strongly toward the partner integration.

As an immediate containment measure, I would introduce sensible timeouts, controlled retries, and potentially a circuit breaker pattern. If the partner system slows down, our application should degrade gracefully rather than accumulate blocked requests and exhaust resources.

I would avoid a full rollback because the release contains a regulatory change that must remain active for the next ten days. I would also avoid major architectural redesigns until I have sufficient evidence about the root cause.

At the same time, I would collect detailed metrics around external dependencies to determine whether latency spikes correlate with the partner API's response times.

I would change course if measurements showed that the bottleneck is actually in the database, the mapping layer, or another internal component. The response should follow the evidence rather than assumptions.

---

## Q07
*Write the message itself, 120-200 words.*

I understand the motivation behind replacing the state-management library and upgrading two major framework versions. I also agree that maintainability is important. However, I do not believe those changes should happen during the sprint immediately before a major release.

Right now, our priority is stability. Introducing multiple foundational changes at the same time would increase risk, make troubleshooting more difficult, and could jeopardize the planned release date.

My proposal is to separate the goals. For the upcoming sprint, we should focus on delivering the release safely and resolving critical issues. At the same time, we can begin a structured assessment of the upgrade effort: identify compatibility issues, build a proof of concept for the proposed state-management solution, and estimate the migration work accurately.

That would allow us to plan the upgrade as a dedicated initiative with proper testing and realistic timelines rather than combining it with release-critical work.

I am not rejecting the idea itself. I am suggesting that we tackle it when the organization can absorb the associated risk more comfortably. If the assessment confirms clear benefits and manageable effort, we can prioritize the upgrade immediately after the release.

---

## Q08
*About 200-250 words.*

With only three screens, state synchronization issues are already appearing, and the application is expected to grow to around forty screens within a year. Given that trajectory, I would move away from managing shared state solely through services and `BehaviorSubject` instances and adopt a more structured state-management approach such as NgRx.

The biggest advantage is having a single source of truth for application state, predictable update flows, and strong debugging capabilities. It also provides consistency that can help less experienced developers work more confidently within the codebase.

I would continue using services for API communication and domain operations, but I would move shared concerns such as selected filters, selected orders, and notification counters into a centralized state store.

The trade-off is a higher upfront complexity and a learning curve for the team. However, given the projected growth of the application, I believe the investment is justified.

I would avoid solving the problem by adding more services and additional `BehaviorSubject` instances. That approach tends to increase complexity and can make synchronization issues even harder to diagnose.

I would reconsider the decision if the expected growth never materialized or if the amount of shared state turned out to be much smaller than anticipated. In that scenario, a lighter-weight solution could remain sufficient.

---

## Q09
*About 250-300 words.*

I would start with a gradual modernization strategy rather than a full rewrite. A twelve-year-old system with no automated tests and strict availability requirements is a classic candidate for reducing risk step by step.

My first move would be to migrate the infrastructure to the cloud with as few application changes as possible. I want to separate infrastructure risk from business-functionality risk. At the same time, I would invest in observability, deployment automation, and an initial set of regression tests covering the most critical business processes.

After that, I would focus on the two modules responsible for most production incidents, especially the one that changes every month. Those areas offer the highest return on investment. I would gradually isolate them behind clear interfaces and begin moving them toward more modern components or services.

The point of no return would not be the first technical migration. It would be the moment when production traffic consistently relies on the new components for critical functionality. Until then, I would maintain rollback options.

I would reject a complete "big bang" rewrite. With eight developers and no automated test coverage, the risk of losing business functionality is too high.

I would change the plan if I discovered major cloud constraints, significantly less technical debt than expected, or practical difficulties isolating key modules. In those cases, I would reconsider the migration order or invest more effort in automated testing before proceeding.

---

## Q10
*About 200-250 words.*

I would choose SQL Server as the primary event store. Twenty million events per month is a significant volume, but it is still well within the capabilities of a properly designed relational platform. The team already knows SQL Server very well, and there is a nightly reporting process that needs to join events with customer data.

I would model events with a set of common fields and a flexible structure for attributes specific to each event type. I would create indexes optimized for the main access pattern: retrieving the latest events for a specific customer quickly and efficiently.

I would be giving up some flexibility that a document database could provide. However, I would gain operational simplicity, existing team expertise, and lower adoption costs.

I would not choose Cosmos DB as the default solution. Although it is already available, introducing another technology means additional monitoring, operational processes, governance, and training. Based on the information provided, I do not see a strong enough reason to justify that complexity.

I would also avoid splitting data across multiple storage technologies from the beginning. I would first solve the primary use case with the simplest solution that meets the requirements.

I would reconsider if query patterns changed significantly, if there were global low-latency requirements across multiple regions, or if actual volumes greatly exceeded forecasts. Under those conditions, a specialized solution could become worthwhile.

---

## Q11
*About 250-300 words.*

The legal requirement to retain evidence for seven years must be satisfied. Therefore, compliance requirements take precedence, while privacy, performance, and cost concerns must be addressed through the implementation approach.

I would not store full request and response payloads directly within the API's primary execution path. Instead, I would capture them asynchronously and send them to a storage platform designed for long-term retention. This would minimize the impact on user-facing latency.

I would apply strong encryption, strict access controls, and automatic retention policies. I would also evaluate pseudonymization or additional protection mechanisms for personal data where regulations allow it. Data minimization cannot eliminate information that must legally be retained, but it can significantly reduce unnecessary exposure.

To protect performance targets, I would use queues or other decoupling mechanisms so that archival processing happens outside the critical request path.

I would reject the idea of storing everything in traditional application logs. That approach would increase costs substantially, create governance challenges, and make compliance more difficult.

I would change the decision if legal requirements allowed alternative forms of evidence, such as retaining only validated subsets of the payloads or cryptographically verifiable records. In that situation, storage volume and operational costs could be reduced significantly.

---

## Q12
*About 250 words.*

My first step would be to bring together sales, compliance, and product stakeholders and turn their positions into measurable business requirements. Before proposing a solution, I need to understand the actual revenue impact of delays and the true compliance risks associated with high-value purchases.

I would not accept the proposal to simply add a checkbox that bypasses approvals. That removes controls without clearly defining who can use it, when it can be used, or how accountability is maintained.

Given the three-week timeline, I would implement explicit approval rules. Purchases above 50,000 would continue to require a second approver to satisfy compliance requirements. For lower-value purchases, I would explore ways to shorten approval times through automation, simplified workflows, or better routing.

I would document functional requirements around approval thresholds, authorized roles, auditability, and exception handling. Non-functional requirements would include security, traceability, availability, and performance expectations.

I would reject any solution that allows controls to be bypassed without an audit trail. I would also avoid redesigning the entire approval platform within the available timeframe.

I would revisit the decision if evidence showed that the lost sales are unrelated to approval delays or if compliance obligations turned out to be stricter than currently described. Either finding would change the balance between speed and risk management.

---

## Q13
*Write the note itself, 120-200 words.*

I need a decision on whether the priority is meeting the original onboarding date or reducing a well-understood operational risk.

Over the last three releases, we experienced four integration defects that required approximately 120 hours of support effort. The current proposal requires about 80 hours of development work to introduce automated contract testing and mandatory validation before connecting the new partner.

The immediate cost is a two-week delay. The expected benefit is a meaningful reduction in the likelihood of repeating issues that we have already encountered multiple times and that have consumed significant operational resources.

We can continue with the original schedule, but we should do so knowing that we are accepting a documented and recurring risk. Alternatively, we can invest two weeks now in controls that will benefit not only this onboarding effort but also future integrations.

My recommendation is to implement the contract tests and validation gate before enabling the new partner. The investment is smaller than the support effort already spent addressing similar issues.

I need your decision on which priority should take precedence: meeting the original launch date or reducing operational risk before onboarding the new partner.

---

## Q14
*About 200 words.*

The first thing I would do is profile the application. There are several obvious suspects, and I do not want to optimize based on assumptions. With 800 rows, updates every two seconds, default change detection, no `trackBy`, and a custom pipe running in every row, there are multiple potential performance bottlenecks.

My initial hypothesis is that Angular is re-evaluating a large portion of the list every time a WebSocket update arrives. Therefore, I would begin by measuring change-detection cycles, rendering activity, and the execution cost of the relative-time pipe.

As immediate actions, I would add `trackBy`, review whether the relative-time values really need to be recalculated so frequently, and evaluate switching relevant components to `OnPush`. These changes are relatively low risk and often provide substantial improvements.

I would postpone a complete rewrite, advanced virtualization strategies, or major architectural changes until performance data confirms that they are necessary. With a bug-fix release due on Friday, the focus should be on targeted improvements.

I would also verify whether every WebSocket message forces updates across all 800 rows or whether updates can be restricted to only the affected items.

I would change direction if profiling showed that the bottleneck is actually in the WebSocket handling, business calculations, or an external dependency. In that case, I would focus directly on the proven source of the slowdown.

---

## Q15
*About 250 words.*

Several design principles are in conflict here. On one side, there is the desire to avoid duplication through shared code. On the other, there is the need to reduce coupling and allow services to evolve and deploy independently. The recent outage suggests that the current balance favors reuse too heavily.

During the next sprint, I would not attempt to eliminate all 120 utilities. That would introduce unnecessary risk before an upcoming release. Instead, I would identify which parts of the package genuinely belong together and which create unnecessary dependencies across services.

I would start by isolating the most volatile functionality and reviewing whether frequently changing code needs to remain inside the shared package. I would also strengthen versioning practices to reduce the likelihood of coordinated deployments causing future disruptions.

I would deliberately allow some duplication if it helps reduce operational coupling between services that evolve at different speeds. Moderate duplication is often less expensive than a shared dependency that can impact multiple systems simultaneously.

I would postpone any large-scale refactoring until after the release. At this stage, reducing operational risk is more important than pursuing architectural purity.

I would reconsider if most of the shared methods contained stable, genuinely common business logic. In that case, a shared library could still make sense, but with clearer boundaries, controlled releases, and well-defined consumer contracts.

---

## Q16
*Write the message itself, 120-200 words.*

I would not recommend making AI coding assistants mandatory solely because a vendor claims they increase delivery speed by 40%. Our own trial results suggest a more nuanced picture.

There are clear positives. The number of pull requests increased by 30%, indicating that developers were producing more code changes. However, review time also increased by 25%, and two defects were traced back to generated code that was not adequately reviewed.

In practical terms, some of the time saved during coding appears to have shifted into the review process. In addition, quality did not show a measurable improvement, since test coverage remained unchanged.

The evidence suggests that AI assistants can be valuable productivity tools, but they do not automatically translate into 40% faster delivery. Their impact depends on how they are used, the experience level of the team, and the quality controls already in place.

My recommendation would be to encourage their use where teams see measurable benefits while maintaining code reviews, engineering standards, and clear human accountability for delivered software.

Before making usage mandatory across the organization, I would extend the evaluation period and assess outcomes across multiple teams, looking at delivery speed, review effort, software quality, and operational impact.
