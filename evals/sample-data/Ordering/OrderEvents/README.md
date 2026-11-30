# OrderEvents

Contract of the Kafka topic that carries order lifecycle events: name, partitions, retention, key and the list of
event types. Producers and consumers are listed in `ConsumerRegistry` and `TopicAcls`. Changing the envelope is a
breaking change for every consumer; raise it with them first.
