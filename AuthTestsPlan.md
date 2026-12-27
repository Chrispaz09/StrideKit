# Authentication integration tests

1. Reuse the API fixture and its guarded LocalDB catalog. Clear shoes before Identity users between cases.
2. Exercise registration, persistence, password hashing, validation and indistinguishable login failures through the real Identity stack.
3. Follow one cookie through login, current user and logout. Check a separate client stays anonymous.
4. Run all backend suites including Shoes. Report contract gaps and migration risks before changing production behavior.
