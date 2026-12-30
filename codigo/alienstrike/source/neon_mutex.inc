/* ARMhf arenas can fall below 0xb0000000 or above 0xf8000000.
 * Keep a record of real private locks in both ranges. A bogus slot must
 * still return EINVAL before pthread_mutex_unlock can dereference it. */
struct neon_lock {
    pthread_mutex_t mutex;
    struct neon_lock *next;
};
static pthread_mutex_t neon_registry_lock = PTHREAD_MUTEX_INITIALIZER;
static struct neon_lock *neon_registry[1024];

static int neon_midrange(uintptr_t v)
{
    return v >= 0xf8000000u || (v >= 0x18000000u && v < 0xb0000000u);
}
static struct neon_lock **neon_bucket(uintptr_t v)
{
    return &neon_registry[((v >> 3) ^ (v >> 13)) & 1023u];
}
static void neon_add_lock(pthread_mutex_t *lock)
{
    uintptr_t v = (uintptr_t)lock;
    if (!neon_midrange(v)) return;
    struct neon_lock *item = (struct neon_lock *)lock;
    struct neon_lock **head = neon_bucket(v);
    pthread_mutex_lock(&neon_registry_lock);
    item->next = *head;
    *head = item;
    pthread_mutex_unlock(&neon_registry_lock);
}
static void neon_drop_lock(uintptr_t v)
{
    if (!neon_midrange(v)) return;
    struct neon_lock **it = neon_bucket(v);
    pthread_mutex_lock(&neon_registry_lock);
    while (*it && (uintptr_t)*it != v) it = &(*it)->next;
    if (*it) *it = (*it)->next;
    pthread_mutex_unlock(&neon_registry_lock);
}
static int neon_known_lock(uintptr_t v)
{
    static int reported;
    pthread_mutex_lock(&neon_registry_lock);
    struct neon_lock *it = *neon_bucket(v);
    while (it && (uintptr_t)it != v) it = it->next;
    int found = it != NULL;
    int first = found && !reported;
    if (first) reported = 1;
    pthread_mutex_unlock(&neon_registry_lock);
    if (first) fprintf(stderr, "[neon/sync] confirmed private mutex at %p\n", (void *)v);
    return found;
}
static pthread_mutex_t *neon_lazy_mutex(unsigned value)
{
    pthread_mutexattr_t attr;
    hybris_set_mutex_attr(value, &attr);
    struct neon_lock *item = malloc(sizeof *item);
    if (!item || pthread_mutex_init(&item->mutex, &attr)) {
        free(item);
        pthread_mutexattr_destroy(&attr);
        return NULL;
    }
    pthread_mutexattr_destroy(&attr);
    neon_add_lock(&item->mutex);
    return &item->mutex;
}
